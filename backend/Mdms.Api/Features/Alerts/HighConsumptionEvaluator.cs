using System.Text.Json;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Alerts;

internal sealed class HighConsumptionEvaluator(MdmsDbContext db, AutomaticAlertWriter writer)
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
                 AS requested(meter_id, ist_date, start_utc, end_utc, occurrence_key)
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
                    SELECT 1 FROM automatic_alert_occurrences AS o
                    WHERE o.meter_id = m.meter_id AND o.alert_type = {AlertType.HighConsumption}
                    AND o.occurrence_key = requested.occurrence_key
              )
            GROUP BY m.meter_id, m.meter_number, m.zone_id, requested.ist_date, s.high_consumption_kwh
            """).ToListAsync(ct);

        int invalidSettings = totals.Where(total => !total.HasValidThreshold)
            .Select(total => total.MeterId).Distinct().Count();
        // Only the earliest unrecorded qualifying day in this batch can create an unresolved alert for a meter.
        var qualifying = totals.Where(total => total.Qualifies())
            .OrderBy(total => total.IstDate)
            .DistinctBy(total => total.MeterId)
            .Select(total => total.ToCandidate())
            .ToArray();

        var alertIds = await writer.PersistAsync(qualifying.Select(candidate => candidate.MeterId).ToArray(),
            _ => Task.FromResult(qualifying), ct);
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

    internal sealed record DailyTotal(
        int MeterId, string MeterNumber, int ZoneId, DateOnly IstDate, decimal? HighConsumptionKwh, decimal DailyKwh)
    {
        public bool HasValidThreshold => HighConsumptionKwh is > 0m;

        public bool Qualifies() => HasValidThreshold && DailyKwh > HighConsumptionKwh;

        public AutomaticAlertCandidate ToCandidate() => new(
            MeterId, ZoneId, AlertType.HighConsumption, AlertSeverity.Critical, HighConsumptionKwh!.Value,
            OccurrenceResource, new MeterAlertDay(MeterId, IstDate).OccurrenceId,
            FormattableString.Invariant(
                $"Meter {MeterNumber} consumed {DailyKwh:0.###} kWh on {IstDate:yyyy-MM-dd} IST, above its daily threshold of {HighConsumptionKwh:0.###} kWh."),
            JsonSerializer.SerializeToNode(new
            {
                meterId = MeterId,
                istDate = IstDate,
                dailyKwh = DailyKwh,
                thresholdKwh = HighConsumptionKwh,
            })!.AsObject(),
            ObservedValue: DailyKwh);
    }
}

internal sealed record EvaluationResult(
    IReadOnlyList<int> AlertIds, int InvalidSettingMeterCount, int MissingMonitoringStartCount = 0);
