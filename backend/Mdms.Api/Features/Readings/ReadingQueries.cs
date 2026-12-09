using Mdms.Api.Features.Meters;
using Mdms.Contracts.Readings;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Readings;
public sealed class ReadingQueries(MdmsDbContext db, MeterQueries meters, TimeProvider clock)
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();

    public async Task<LatestReadingsDto?> GetLatestAsync(int meterId, DateTimeOffset? cursor, int limit, CancellationToken ct)
    {
        var stream = db.MeterReadings.AsNoTracking().Where(r => r.MeterId == meterId);
        var window = cursor is { } after
            ? stream.Where(r => r.ReadAt > after).OrderBy(r => r.ReadAt).Take(limit + 1)
            : stream.OrderByDescending(r => r.ReadAt).Take(limit);

        // An authorized meter with no eligible readings still produces one empty row.
        // Authorize and read in one statement so a transfer cannot expose data between the two.
        var scoped = from meter in meters.InScope()
                     where meter.MeterId == meterId
                     join reading in window on meter.MeterId equals reading.MeterId into readings
                     from reading in readings.DefaultIfEmpty()
                     select reading;
        var ordered = cursor.HasValue ? scoped.OrderBy(r => r.ReadAt) : scoped.OrderByDescending(r => r.ReadAt);
        var rows = await ordered
            .Select(r => r == null ? null : new LatestReadingDto(r.ReadingId, r.ReadAt, r.RegisterKwh, r.ConsumptionKwh))
            .ToListAsync(ct);

        if (rows.Count == 0) return null;

        bool hasMore = rows.Count > limit;
        if (hasMore) rows.RemoveAt(limit);
        if (cursor is null) rows.Reverse();

        var page = rows.OfType<LatestReadingDto>().ToArray();
        return new(meterId, page, page.LastOrDefault()?.ReadAt ?? cursor, hasMore, clock.GetUtcNow());
    }

    public async Task<IReadOnlyList<DailyReadingDto>?> GetDailyAsync(
        int meterId, DateOnly from, DateOnly to, CancellationToken ct, DateTimeOffset? through = null)
    {
        var buckets = await ReadBucketsAsync(meterId, from, to, through, hourly: false, ct);
        return buckets?.Select(bucket => new DailyReadingDto
            {
                Date = bucket.Date!.Value,
                ReadingKwh = bucket.RegisterKwh!.Value,
                ConsumptionKwh = bucket.ConsumptionKwh!.Value,
            })
            .ToList();
    }

    public async Task<IReadOnlyList<HourlyReadingDto>?> GetHourlyAsync(int meterId, DateOnly date, CancellationToken ct,
        DateTimeOffset? through = null, bool aggregate = false)
    {
        if (aggregate)
        {
            var buckets = await ReadBucketsAsync(meterId, date, date, through, hourly: true, ct);
            return buckets?.Select(bucket => new HourlyReadingDto
            {
                Hour = bucket.Hour!.Value,
                ReadingKwh = bucket.RegisterKwh!.Value,
                ConsumptionKwh = bucket.ConsumptionKwh!.Value,
            }).ToList();
        }

        var start = IstMidnightUtc(date);
        var end = IstMidnightUtc(date.AddDays(1));
        var window = ChartReadings(meterId, start, end, through);
        var rows = await (
            from meter in meters.InScope()
            where meter.MeterId == meterId
            join reading in window on meter.MeterId equals reading.MeterId into readings
            from reading in readings.DefaultIfEmpty()
            orderby reading.ReadAt
            select new
            {
                ReadAt = (DateTimeOffset?)reading.ReadAt,
                RegisterKwh = (decimal?)reading.RegisterKwh,
                ConsumptionKwh = (decimal?)reading.ConsumptionKwh,
            }).ToListAsync(ct);

        if (rows.Count == 0) return null;

        return rows
            .Where(row => row.ReadAt.HasValue)
            .Select(row => new HourlyReadingDto
            {
                Hour = row.ReadAt!.Value.ToOffset(Ist).Hour,
                ReadingKwh = row.RegisterKwh!.Value,
                ConsumptionKwh = row.ConsumptionKwh!.Value,
            })
            .ToList();
    }

    private async Task<ReadingBucket[]?> ReadBucketsAsync(
        int meterId, DateOnly from, DateOnly to, DateTimeOffset? through, bool hourly, CancellationToken ct)
    {
        var window = ChartReadings(meterId, IstMidnightUtc(from), IstMidnightUtc(to.AddDays(1)), through);
        var buckets = window
            .Select(r => new { r.MeterId, r.ReadAt, r.ConsumptionKwh, Local = r.ReadAt.UtcDateTime.AddMinutes(Ist.TotalMinutes) })
            .GroupBy(r => new { r.MeterId, Date = DateOnly.FromDateTime(r.Local), Hour = hourly ? r.Local.Hour : 0 })
            .Select(g => new
            {
                g.Key.MeterId,
                g.Key.Date,
                g.Key.Hour,
                LastAt = g.Max(r => r.ReadAt),
                ConsumptionKwh = g.Sum(r => r.ConsumptionKwh),
            });

        // Get the actual last register for each bucket from the unique meter/timestamp index.
        var summaries = from bucket in buckets
                        join latest in db.MeterReadings.AsNoTracking()
                            on new { bucket.MeterId, ReadAt = bucket.LastAt } equals new { latest.MeterId, latest.ReadAt }
                        select new { bucket.MeterId, bucket.Date, bucket.Hour, latest.RegisterKwh, bucket.ConsumptionKwh };

        // The scoped meter anchors the left join. No row means 404; an empty authorized meter
        // returns one row with null bucket values. Authorization and data use the same snapshot.
        var rows = await (
            from meter in meters.InScope()
            where meter.MeterId == meterId
            join summary in summaries on meter.MeterId equals summary.MeterId into results
            from summary in results.DefaultIfEmpty()
            orderby summary.Date, summary.Hour
            select new ReadingBucket((DateOnly?)summary.Date, (int?)summary.Hour,
                (decimal?)summary.RegisterKwh, (decimal?)summary.ConsumptionKwh))
            .ToListAsync(ct);

        return rows.Count == 0 ? null : rows.Where(row => row.Date.HasValue).ToArray();
    }

    private sealed record ReadingBucket(DateOnly? Date, int? Hour, decimal? RegisterKwh, decimal? ConsumptionKwh);

    private IQueryable<MeterReading> ChartReadings(int meterId, DateTimeOffset start, DateTimeOffset end, DateTimeOffset? through)
    {
        var rows = db.MeterReadings.AsNoTracking()
            .Where(r => r.MeterId == meterId && r.ReadAt >= start && r.ReadAt < end);
        if (through is { } cutoff)
        {
            var utc = cutoff.ToUniversalTime();
            rows = rows.Where(r => r.ReadAt <= utc);
        }
        return rows;
    }
}
