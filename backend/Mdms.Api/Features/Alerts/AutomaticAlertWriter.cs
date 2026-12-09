using System.Data;
using System.Text.Json.Nodes;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Alerts;

internal sealed record AutomaticAlertCandidate(
    int MeterId, 
    int ZoneId, 
    string Type, 
    string Severity, 
    decimal Threshold,
    string OccurrenceResource, 
    string OccurrenceId, 
    string Message, 
    JsonObject Details, 
    decimal? ObservedValue = null);

internal sealed class AutomaticAlertWriter(MdmsDbContext db, TimeProvider clock)
{
    public async Task<int[]> PersistAsync(int[] meterIds,
        Func<CancellationToken, Task<AutomaticAlertCandidate[]>> getCandidates, CancellationToken ct)
    {
        if (meterIds.Length == 0) return [];
        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Read committed gives eligibility and occurrence checks a fresh snapshot after the meter locks.
        await db.Database.SqlQuery<int>($"""
            SELECT meter_id AS "Value"
            FROM meters
            WHERE meter_id = ANY ({meterIds})
            ORDER BY meter_id
            FOR NO KEY UPDATE
            """).ToListAsync(ct);

        var candidates = await getCandidates(ct);
        int[] inserted = candidates.Length == 0 ? [] : await InsertAsync(candidates, clock.GetUtcNow(), ct);
        await transaction.CommitAsync(ct);
        return inserted;
    }

    private async Task<int[]> InsertAsync(AutomaticAlertCandidate[] candidates, DateTimeOffset now, CancellationToken ct)
    {
        var byRule = candidates.ToDictionary(candidate => (candidate.MeterId, candidate.Type));
        var meterIds = candidates.Select(candidate => candidate.MeterId).ToArray();
        var zoneIds = candidates.Select(candidate => candidate.ZoneId).ToArray();
        var types = candidates.Select(candidate => candidate.Type).ToArray();
        var severities = candidates.Select(candidate => candidate.Severity).ToArray();
        var thresholds = candidates.Select(candidate => candidate.Threshold).ToArray();
        var observed = candidates.Select(candidate => candidate.ObservedValue).ToArray();
        var occurrences = candidates.Select(candidate => candidate.OccurrenceId).ToArray();
        var messages = candidates.Select(candidate => candidate.Message).ToArray();

        // Keep the conflict predicate literal so PostgreSQL can infer the D2.2 partial index.
        var inserted = await db.Database.SqlQuery<InsertedAlert>($"""
            INSERT INTO alerts (meter_id, type, severity, status, message, created_at, observed_value, threshold)
            SELECT candidate.meter_id, candidate.type, candidate.severity, {AlertStatus.Open}, candidate.message, {now},
                   candidate.observed_value, candidate.threshold
            FROM unnest({meterIds}, {zoneIds}, {types}, {severities}, {thresholds}, {occurrences}, {messages}, {observed})
                 AS candidate(meter_id, zone_id, type, severity, threshold, occurrence_key, message, observed_value)
            JOIN meters AS m ON m.meter_id = candidate.meter_id AND m.zone_id = candidate.zone_id
            JOIN zone_settings AS s ON s.zone_id = m.zone_id
            WHERE m.status = {MeterStatus.Active}
              AND candidate.threshold = CASE candidate.type
                  WHEN {AlertType.HighConsumption} THEN s.high_consumption_kwh
                  WHEN {AlertType.LowConsumption} THEN s.low_consumption_kwh
                  WHEN {AlertType.AbnormalReading} THEN s.abnormal_readings_per_day
                  WHEN {AlertType.InactiveMeter} THEN s.inactive_meter_hours
              END
              AND NOT EXISTS (
                    SELECT 1 FROM automatic_alert_occurrences AS o
                    WHERE o.meter_id = candidate.meter_id AND o.alert_type = candidate.type
                    AND o.occurrence_key = candidate.occurrence_key
              )
            ON CONFLICT (meter_id, type)
                WHERE status <> 'Resolved' AND type IN ('High consumption', 'Low consumption', 'Abnormal reading', 'Inactive meter')
            DO NOTHING
            RETURNING alert_id, meter_id, type
            """).ToListAsync(ct);

        foreach (var alert in inserted)
        {
            var candidate = byRule[(alert.MeterId, alert.Type)];
            db.AutomaticAlertOccurrences.Add(new AutomaticAlertOccurrence
            {
                MeterId = alert.MeterId,
                AlertType = alert.Type,
                OccurrenceKey = candidate.OccurrenceId,
                CreatedAt = now,
            });
            candidate.Details["alertId"] = alert.AlertId;
            db.AuditLogs.Add(new AuditLog
            {
                ZoneId = candidate.ZoneId,
                LoggedAt = now,
                ActionType = "Create automatic alert",
                ResourceType = candidate.OccurrenceResource,
                ResourceId = candidate.OccurrenceId,
                Status = AuditStatus.Success,
                DetailsJson = candidate.Details.ToJsonString(),
            });
        }
        if (inserted.Count > 0) await db.SaveChangesAsync(ct);
        return inserted.Select(alert => alert.AlertId).ToArray();
    }

    private sealed record InsertedAlert(int AlertId, int MeterId, string Type);
}
