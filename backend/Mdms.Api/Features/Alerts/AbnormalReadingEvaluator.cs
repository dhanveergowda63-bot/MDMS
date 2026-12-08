using System.Text.Json;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Alerts;

internal sealed class AbnormalReadingEvaluator(
    MdmsDbContext db, AutomaticAlertWriter writer, IOptions<HighConsumptionOptions> options)
{
    private const string OccurrenceResource = "AbnormalReadingOccurrence";

    public async Task<EvaluationResult> EvaluateAsync(IReadOnlyList<MeterAlertDay> keys, CancellationToken ct)
    {
        var settings = options.Value;
        if (!settings.Enabled || !settings.AbnormalReadingEnabled || keys.Count == 0) return new([], 0);

        int minimumSeconds = settings.MinimumReadingIntervalSeconds - settings.ReadingIntervalToleranceSeconds;
        var minimumInterval = TimeSpan.FromSeconds(minimumSeconds);
        var days = keys.Distinct().ToArray();
        var meterIds = days.Select(key => key.MeterId).ToArray();
        var istDates = days.Select(key => key.IstDate).ToArray();
        var startsUtc = istDates.Select(MeterAlertDay.StartUtc).ToArray();
        var endsUtc = istDates.Select(MeterAlertDay.EndUtc).ToArray();
        var occurrences = days.Select(key => key.OccurrenceId).ToArray();

        // The meter/timestamp index serves both the predecessor lookup and the bounded daily range.
        var totals = await db.Database.SqlQuery<DailyFrequency>($"""
            SELECT m.meter_id, m.meter_number, m.zone_id, requested.ist_date,
                   s.abnormal_readings_per_day, frequency.event_count
            FROM unnest({meterIds}, {istDates}, {startsUtc}, {endsUtc}, {occurrences})
                 AS requested(meter_id, ist_date, start_utc, end_utc, occurrence_key)
            JOIN meters AS m ON m.meter_id = requested.meter_id
            LEFT JOIN zone_settings AS s ON s.zone_id = m.zone_id
            LEFT JOIN LATERAL (
                SELECT r.read_at
                FROM meter_readings AS r
                WHERE r.meter_id = m.meter_id AND r.read_at < requested.start_utc
                ORDER BY r.read_at DESC
                LIMIT 1
            ) AS predecessor ON true
            CROSS JOIN LATERAL (
                SELECT COUNT(*) FILTER (WHERE sample.read_at > sample.previous_at
                    AND sample.read_at - sample.previous_at < {minimumInterval}) AS event_count
                FROM (
                    SELECT r.read_at, LAG(r.read_at, 1, predecessor.read_at) OVER (ORDER BY r.read_at) AS previous_at
                    FROM meter_readings AS r
                    WHERE r.meter_id = m.meter_id AND r.read_at >= requested.start_utc AND r.read_at < requested.end_utc
                ) AS sample
            ) AS frequency
            WHERE m.status = {MeterStatus.Active}
              AND NOT EXISTS (
                    SELECT 1 FROM alerts AS a WHERE a.meter_id = m.meter_id
                    AND a.type = {AlertType.AbnormalReading} AND a.status <> {AlertStatus.Resolved}
              )
              AND NOT EXISTS (
                    SELECT 1 FROM automatic_alert_occurrences AS o
                    WHERE o.meter_id = m.meter_id AND o.alert_type = {AlertType.AbnormalReading}
                    AND o.occurrence_key = requested.occurrence_key
              )
            """).ToListAsync(ct);

        int invalidSettings = totals.Where(total => total.AbnormalReadingsPerDay is null or < 1 or > 100)
            .Select(total => total.MeterId).Distinct().Count();
        // An unresolved alert blocks the other days, so prefer the earliest eligible occurrence in this batch.
        var qualifying = totals.Where(total => total.AbnormalReadingsPerDay is >= 1 and <= 100 &&
                                               total.EventCount > total.AbnormalReadingsPerDay)
            .OrderBy(total => total.IstDate)
            .DistinctBy(total => total.MeterId)
            .Select(total => new AutomaticAlertCandidate(
                total.MeterId, total.ZoneId, AlertType.AbnormalReading, AlertSeverity.Warning,
                total.AbnormalReadingsPerDay!.Value,
                OccurrenceResource, new MeterAlertDay(total.MeterId, total.IstDate).OccurrenceId,
                FormattableString.Invariant(
                    $"Meter {total.MeterNumber} had {total.EventCount} abnormal-frequency events on {total.IstDate:yyyy-MM-dd} IST, above its daily threshold of {total.AbnormalReadingsPerDay}. The effective minimum interval is {minimumSeconds} seconds."),
                JsonSerializer.SerializeToNode(new
                {
                    meterId = total.MeterId,
                    istDate = total.IstDate,
                    eventCount = total.EventCount,
                    threshold = total.AbnormalReadingsPerDay,
                    effectiveMinimumIntervalSeconds = minimumSeconds,
                })!.AsObject()))
            .ToArray();

        var alertIds = await writer.PersistAsync(qualifying.Select(candidate => candidate.MeterId).ToArray(),
            _ => Task.FromResult(qualifying), ct);
        return new(alertIds, invalidSettings);
    }

    private sealed record DailyFrequency(
        int MeterId, string MeterNumber, int ZoneId, DateOnly IstDate, int? AbnormalReadingsPerDay, long EventCount);
}
