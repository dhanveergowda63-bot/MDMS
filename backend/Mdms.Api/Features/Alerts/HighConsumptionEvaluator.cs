using System.Data;
using System.Text.Json;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Alerts;

internal sealed class HighConsumptionEvaluator(MdmsDbContext db, TimeProvider clock)
{
    private const string OccurrenceResource = "HighConsumptionOccurrence";

    public async Task<EvaluationResult> EvaluateAsync(IReadOnlyList<MeterAlertDay> keys, CancellationToken ct)
    {
        if (keys.Count == 0) return new([], 0);

        var days = keys.Distinct().ToArray();
        var meterIds = days.Select(key => key.MeterId).ToArray();
        var istDates = days.Select(key => key.IstDate).ToArray();
        var startsUtc = istDates.Select(MeterAlertDay.StartUtc).ToArray();
        var endsUtc = istDates.Select(MeterAlertDay.EndUtc).ToArray();
        var occurrences = days.Select(key => key.OccurrenceId).ToArray();

        var totals = await db.Database.SqlQuery<DailyTotal>($"""
            SELECT m.meter_id, m.meter_number, m.zone_id, requested.ist_date, s.high_consumption_kwh,
                   COALESCE(SUM(r.consumption_kwh), 0) AS daily_kwh
            FROM unnest({meterIds}, {istDates}, {startsUtc}, {endsUtc}, {occurrences})
                 AS requested(meter_id, ist_date, start_utc, end_utc, occurrence_id)
            JOIN meters AS m ON m.meter_id = requested.meter_id
            LEFT JOIN zone_settings AS s ON s.zone_id = m.zone_id
            LEFT JOIN meter_readings AS r
                ON r.meter_id = m.meter_id AND r.read_at >= requested.start_utc AND r.read_at < requested.end_utc
            WHERE m.status = {MeterStatus.Active}
              AND NOT EXISTS (
                    SELECT 1 FROM alerts AS a WHERE a.meter_id = m.meter_id
                    AND a.type = {AlertType.HighConsumption} AND a.status <> {AlertStatus.Resolved}
              )
              AND NOT EXISTS (
                    SELECT 1 FROM audit_logs AS l WHERE l.resource_type = {OccurrenceResource}
                    AND l.resource_id = requested.occurrence_id
              )
            GROUP BY m.meter_id, m.meter_number, m.zone_id, requested.ist_date, s.high_consumption_kwh
            """).ToListAsync(ct);

        int invalidSettings = totals.Where(total => total.HighConsumptionKwh is null or <= 0m)
            .Select(total => total.MeterId).Distinct().Count();
        // Only the earliest unrecorded qualifying day in this batch can create an unresolved alert for a meter.
        var qualifying = totals.Where(total => total.HighConsumptionKwh is > 0m && total.DailyKwh > total.HighConsumptionKwh)
            .OrderBy(total => total.IstDate)
            .DistinctBy(total => total.MeterId)
            .ToDictionary(total => total.MeterId);

        IReadOnlyList<int> alertIds = qualifying.Count == 0 ? [] : await InsertAsync(qualifying, ct);
        return new(alertIds, invalidSettings);
    }

    internal Task<int[]> FindRecoveryMetersAsync(int after, int limit, DateOnly first, DateOnly last, CancellationToken ct)
    {
        var start = MeterAlertDay.StartUtc(first);
        var end = MeterAlertDay.EndUtc(last);
        return db.Meters.AsNoTracking()
            .Where(meter => meter.MeterId > after && meter.Status == MeterStatus.Active &&
                meter.Readings.Any(reading => reading.ReadAt >= start && reading.ReadAt < end))
            .OrderBy(meter => meter.MeterId)
            .Take(limit)
            .Select(meter => meter.MeterId)
            .ToArrayAsync(ct);
    }

    private async Task<int[]> InsertAsync(Dictionary<int, DailyTotal> qualifying, CancellationToken ct)
    {
        var meterIds = qualifying.Keys.ToArray();
        var zoneIds = meterIds.Select(id => qualifying[id].ZoneId).ToArray();
        var thresholds = meterIds.Select(id => qualifying[id].HighConsumptionKwh!.Value).ToArray();
        var occurrences = meterIds.Select(id => new MeterAlertDay(id, qualifying[id].IstDate).OccurrenceId).ToArray();
        var messages = meterIds.Select(id =>
        {
            var total = qualifying[id];
            return FormattableString.Invariant(
                $"Meter {total.MeterNumber} consumed {total.DailyKwh:0.###} kWh on {total.IstDate:yyyy-MM-dd} IST, above its daily threshold of {total.HighConsumptionKwh:0.###} kWh.");
        }).ToArray();

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Lock only qualifying meters. The insert rechecks eligibility and the occurrence
        // in a fresh snapshot after any earlier evaluator releases the meter lock.
        await db.Database.SqlQuery<int>($"""
            SELECT meter_id AS "Value"
            FROM meters
            WHERE meter_id = ANY ({meterIds})
            ORDER BY meter_id
            FOR NO KEY UPDATE
            """).ToListAsync(ct);

        var now = clock.GetUtcNow();
        // Keep the conflict predicate literal so PostgreSQL can infer the D2.2 partial index.
        var inserted = await db.Database.SqlQuery<InsertedAlert>($"""
            INSERT INTO alerts (meter_id, type, severity, status, message, created_at)
            SELECT candidate.meter_id, {AlertType.HighConsumption}, {AlertSeverity.Critical}, {AlertStatus.Open}, candidate.message, {now}
            FROM unnest({meterIds}, {zoneIds}, {thresholds}, {occurrences}, {messages})
                 AS candidate(meter_id, zone_id, threshold_kwh, occurrence_id, message)
            JOIN meters AS m ON m.meter_id = candidate.meter_id AND m.zone_id = candidate.zone_id
            JOIN zone_settings AS s ON s.zone_id = m.zone_id
            WHERE m.status = {MeterStatus.Active} AND s.high_consumption_kwh = candidate.threshold_kwh
              AND NOT EXISTS (
                    SELECT 1 FROM audit_logs AS l WHERE l.resource_type = {OccurrenceResource}
                    AND l.resource_id = candidate.occurrence_id
              )
            ON CONFLICT (meter_id, type)
                WHERE status <> 'Resolved' AND type IN ('High consumption', 'Low consumption', 'Abnormal reading', 'Inactive meter')
            DO NOTHING
            RETURNING alert_id, meter_id
            """).ToListAsync(ct);

        // Store a structured occurrence identity with the alert in the same transaction.
        foreach (var alert in inserted)
        {
            var total = qualifying[alert.MeterId];
            db.AuditLogs.Add(new AuditLog
            {
                ZoneId = total.ZoneId,
                LoggedAt = now,
                ActionType = "Create automatic alert",
                ResourceType = OccurrenceResource,
                ResourceId = new MeterAlertDay(total.MeterId, total.IstDate).OccurrenceId,
                Status = AuditStatus.Success,
                DetailsJson = JsonSerializer.Serialize(new
                {
                    alertId = alert.AlertId,
                    meterId = total.MeterId,
                    istDate = total.IstDate,
                    dailyKwh = total.DailyKwh,
                    thresholdKwh = total.HighConsumptionKwh,
                }),
            });
        }
        if (inserted.Count > 0) await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return inserted.Select(alert => alert.AlertId).ToArray();
    }

    private sealed record DailyTotal(
        int MeterId, string MeterNumber, int ZoneId, DateOnly IstDate, decimal? HighConsumptionKwh, decimal DailyKwh);

    private sealed record InsertedAlert(int AlertId, int MeterId);
}

internal sealed record EvaluationResult(IReadOnlyList<int> AlertIds, int InvalidSettingMeterCount);
