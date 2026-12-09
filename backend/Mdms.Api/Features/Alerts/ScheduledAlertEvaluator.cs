using System.Text.Json;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Alerts;

internal sealed class ScheduledAlertEvaluator(
    MdmsDbContext db, AutomaticAlertWriter writer, IOptions<HighConsumptionOptions> options)
{
    private const string LowOccurrence = "LowConsumptionOccurrence";
    private const string InactiveOccurrence = "InactiveMeterOccurrence";

    internal static DateOnly[] CompletedDays(DateTimeOffset now, HighConsumptionOptions settings)
    {
        var cutoff = now - TimeSpan.FromMinutes(settings.LowConsumptionGraceMinutes);
        int last = MeterAlertDay.DateInIst(cutoff).DayNumber - 1;
        int first = Math.Max(0, last - settings.RecoveryLookbackDays + 1);
        return Enumerable.Range(first, last - first + 1).Select(DateOnly.FromDayNumber).ToArray();
    }

    public Task<int[]> FindActiveMetersAsync(int after, int limit, CancellationToken ct) => db.Meters.AsNoTracking()
        .Where(meter => meter.MeterId > after && meter.Status == MeterStatus.Active)
        .OrderBy(meter => meter.MeterId)
        .Select(meter => meter.MeterId)
        .Take(limit)
        .ToArrayAsync(ct);

    public async Task<EvaluationResult> EvaluateLowAsync(MeterAlertDay[] days, DateTimeOffset now, CancellationToken ct)
    {
        if (days.Length == 0) return new([], 0);
        var totals = await LoadLowTotalsAsync(days, now, ct);
        var invalidSettings = totals.Where(total => total.Threshold is null or < 0m)
            .Select(total => total.MeterId).Distinct().Count();
        var settings = options.Value;
        var qualifyingDays = totals.Where(total => total.Qualifies(settings))
            .Select(total => new MeterAlertDay(total.MeterId, total.IstDate)).ToArray();

        var ids = await writer.PersistAsync(qualifyingDays.Select(day => day.MeterId).Distinct().ToArray(), async token =>
        {
            var rechecked = await LoadLowTotalsAsync(qualifyingDays, now, token);
            return rechecked.Where(total => total.Qualifies(settings))
                .OrderBy(total => total.IstDate)
                .DistinctBy(total => total.MeterId)
                .Select(total => total.ToCandidate())
                .ToArray();
        }, ct);
        return new(ids, invalidSettings);
    }

    public async Task<EvaluationResult> EvaluateInactiveAsync(int[] meterIds, DateTimeOffset now, CancellationToken ct)
    {
        if (meterIds.Length == 0) return new([], 0);
        var rows = await LoadInactivityAsync(meterIds, ct);
        int invalid = rows.Count(row => !row.HasValidThreshold);
        int missingStart = rows.Count(row => row.HasValidThreshold && row.Episode is null);
        var candidates = InactiveCandidates(rows, now);
        if (candidates.Length == 0) return new([], invalid, missingStart);

        var keys = candidates.Select(candidate => candidate.OccurrenceId).ToArray();
        var recorded = await db.AutomaticAlertOccurrences.AsNoTracking()
            .Where(occurrence => meterIds.Contains(occurrence.MeterId) && occurrence.AlertType == AlertType.InactiveMeter &&
                                 keys.Contains(occurrence.OccurrenceKey))
            .Select(occurrence => occurrence.OccurrenceKey)
            .ToListAsync(ct);
        var recordedKeys = recorded.ToHashSet(StringComparer.Ordinal);
        var qualifyingIds = candidates.Where(candidate => !recordedKeys.Contains(candidate.OccurrenceId))
            .Select(candidate => candidate.MeterId).ToArray();

        var ids = await writer.PersistAsync(qualifyingIds, async token =>
            InactiveCandidates(await LoadInactivityAsync(qualifyingIds, token), now), ct);
        return new(ids, invalid, missingStart);
    }

    private Task<List<LowDailyTotal>> LoadLowTotalsAsync(MeterAlertDay[] days, DateTimeOffset now, CancellationToken ct) =>
        db.Database.SqlQuery<LowDailyTotal>(BuildLowTotalsQuery(days, now, options.Value)).ToListAsync(ct);

    internal static FormattableString BuildLowTotalsQuery(MeterAlertDay[] days, DateTimeOffset now, HighConsumptionOptions settings)
    {
        var meterIds = days.Select(day => day.MeterId).ToArray();
        var dates = days.Select(day => day.IstDate).ToArray();
        var starts = dates.Select(MeterAlertDay.StartUtc).ToArray();
        var ends = dates.Select(MeterAlertDay.EndUtc).ToArray();
        var occurrences = days.Select(day => day.OccurrenceId).ToArray();
        var completedBy = now.AddMinutes(-settings.LowConsumptionGraceMinutes);
        return $"""
            SELECT m.meter_id, m.meter_number, m.zone_id, requested.ist_date,
                   s.low_consumption_kwh AS threshold, daily.daily_kwh, daily.sample_count,
                   previous.read_at AS previous_at, daily.first_at, daily.last_at,
                   following.read_at AS following_at, daily.max_gap_seconds
            FROM unnest({meterIds}, {dates}, {starts}, {ends}, {occurrences})
                 AS requested(meter_id, ist_date, start_utc, end_utc, occurrence_key)
            JOIN meters AS m ON m.meter_id = requested.meter_id
            LEFT JOIN zone_settings AS s ON s.zone_id = m.zone_id
            CROSS JOIN LATERAL (
                SELECT COALESCE(SUM(r.consumption_kwh), 0) AS daily_kwh, COUNT(*) AS sample_count,
                       MIN(r.read_at) AS first_at, MAX(r.read_at) AS last_at,
                       MAX(EXTRACT(EPOCH FROM (r.read_at - r.previous_at))) AS max_gap_seconds
                FROM (
                    SELECT read_at, consumption_kwh, LAG(read_at) OVER (ORDER BY read_at) AS previous_at
                    FROM meter_readings
                    WHERE meter_id = m.meter_id AND read_at >= requested.start_utc AND read_at < requested.end_utc
                ) AS r
            ) AS daily
            LEFT JOIN LATERAL (
                SELECT read_at FROM meter_readings
                WHERE meter_id = m.meter_id AND read_at < requested.start_utc
                ORDER BY read_at DESC LIMIT 1
            ) AS previous ON true
            LEFT JOIN LATERAL (
                SELECT read_at FROM meter_readings
                WHERE meter_id = m.meter_id AND read_at >= requested.end_utc AND read_at <= {now}
                ORDER BY read_at LIMIT 1
            ) AS following ON true
            WHERE m.status = {MeterStatus.Active}
              AND requested.end_utc <= {completedBy}
              AND (m.activated_at IS NULL OR m.activated_at <= requested.start_utc)
              AND NOT EXISTS (
                    SELECT 1 FROM alerts AS a WHERE a.meter_id = m.meter_id
                    AND a.type = {AlertType.LowConsumption} AND a.status <> {AlertStatus.Resolved}
              )
              AND NOT EXISTS (
                    SELECT 1 FROM automatic_alert_occurrences AS o
                    WHERE o.meter_id = m.meter_id AND o.alert_type = {AlertType.LowConsumption}
                    AND o.occurrence_key = requested.occurrence_key
              )
            """;
    }

    private Task<List<InactivityStatus>> LoadInactivityAsync(int[] meterIds, CancellationToken ct) =>
        db.Database.SqlQuery<InactivityStatus>($"""
            SELECT m.meter_id, m.meter_number, m.zone_id, m.activated_at,
                   latest.read_at AS latest_read_at, latest.reading_id AS latest_reading_id, s.inactive_meter_hours
            FROM meters AS m
            LEFT JOIN zone_settings AS s ON s.zone_id = m.zone_id
            LEFT JOIN LATERAL (
                SELECT reading_id, read_at FROM meter_readings
                WHERE meter_id = m.meter_id
                ORDER BY read_at DESC LIMIT 1
            ) AS latest ON true
            WHERE m.meter_id = ANY ({meterIds}) AND m.status = {MeterStatus.Active}
              AND NOT EXISTS (
                    SELECT 1 FROM alerts AS a WHERE a.meter_id = m.meter_id
                    AND a.type = {AlertType.InactiveMeter} AND a.status <> {AlertStatus.Resolved}
              )
            """).ToListAsync(ct);

    private static AutomaticAlertCandidate[] InactiveCandidates(IEnumerable<InactivityStatus> rows, DateTimeOffset now) =>
        rows.Select(row => row.CreateCandidate(now)).OfType<AutomaticAlertCandidate>().ToArray();

    internal sealed record LowDailyTotal(
        int MeterId, string MeterNumber, int ZoneId, DateOnly IstDate, decimal? Threshold, decimal DailyKwh,
        long SampleCount, DateTimeOffset? PreviousAt, DateTimeOffset? FirstAt, DateTimeOffset? LastAt,
        DateTimeOffset? FollowingAt, decimal? MaxGapSeconds)
    {
        public bool Qualifies(HighConsumptionOptions settings) =>
            Threshold is > 0m && DailyKwh < Threshold && SampleCount >= 2 &&
            PreviousAt is { } previous && FirstAt is { } first && LastAt is { } last && FollowingAt is { } following &&
            first - previous <= TimeSpan.FromSeconds(settings.LowConsumptionBoundaryGapSeconds) &&
            following - last <= TimeSpan.FromSeconds(settings.LowConsumptionBoundaryGapSeconds) &&
            MaxGapSeconds is { } gap && gap <= settings.LowConsumptionMaxGapSeconds;

        public AutomaticAlertCandidate ToCandidate() => new(
            MeterId, ZoneId, AlertType.LowConsumption, AlertSeverity.Info, Threshold!.Value,
            LowOccurrence, new MeterAlertDay(MeterId, IstDate).OccurrenceId,
            FormattableString.Invariant(
                $"Meter {MeterNumber} consumed {DailyKwh:0.###} kWh on {IstDate:yyyy-MM-dd} IST, below its daily threshold of {Threshold:0.###} kWh."),
            JsonSerializer.SerializeToNode(new
            {
                meterId = MeterId,
                istDate = IstDate,
                dailyKwh = DailyKwh,
                thresholdKwh = Threshold,
            })!.AsObject(),
            ObservedValue: DailyKwh);
    }

    internal sealed record InactivityStatus(
        int MeterId, string MeterNumber, int ZoneId, DateTimeOffset? ActivatedAt, DateTimeOffset? LatestReadAt,
        long? LatestReadingId, int? InactiveMeterHours)
    {
        public bool HasValidThreshold => InactiveMeterHours is >= 1 and <= 720;

        public (DateTimeOffset ReferenceAt, string Key)? Episode
        {
            get
            {
                if (LatestReadAt is { } last && LatestReadingId is { } readingId &&
                    (ActivatedAt is null || last >= ActivatedAt))
                    return (last, FormattableString.Invariant($"{MeterId}:reading:{readingId}"));
                if (ActivatedAt is { } activated)
                    return (activated, FormattableString.Invariant($"{MeterId}:activation:{activated.UtcTicks}"));
                return null;
            }
        }

        public AutomaticAlertCandidate? CreateCandidate(DateTimeOffset now)
        {
            if (!HasValidThreshold || Episode is not { } episode) return null;
            int hours = InactiveMeterHours!.Value;
            var elapsed = now - episode.ReferenceAt;
            if (elapsed < TimeSpan.FromHours(hours)) return null;

            return new(MeterId, ZoneId, AlertType.InactiveMeter, AlertSeverity.Warning, hours,
                InactiveOccurrence, episode.Key,
                FormattableString.Invariant(
                    $"Meter {MeterNumber} has been inactive for {elapsed.TotalHours:0.##} hours since {episode.ReferenceAt.UtcDateTime:yyyy-MM-dd HH:mm:ss} UTC. Its threshold is {hours} hours."),
                JsonSerializer.SerializeToNode(new
                {
                    meterId = MeterId,
                    referenceAt = episode.ReferenceAt,
                    elapsedHours = elapsed.TotalHours,
                    thresholdHours = hours,
                })!.AsObject());
        }
    }
}
