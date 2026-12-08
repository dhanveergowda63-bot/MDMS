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
        // 1. No such meter -> null -> 404 in the controller.
        if (!await meters.Project().AnyAsync(m => m.Id == meterId, ct))
        {
            return null;
        }

        // 2. Period borders in UTC, as in audit-logs.
        var start = IstMidnightUtc(from);
        var end = IstMidnightUtc(to.AddDays(1));

        // 3. Load the rows of this period, oldest first.
        var rows = await ChartReadings(meterId, start, end, through)
            .OrderBy(r => r.ReadAt)
            .Select(r => new { r.ReadAt, r.RegisterKwh, r.ConsumptionKwh })
            .ToListAsync(ct);

        // 4. Group by India date in C#.
        return rows
            .GroupBy(r => DateOnly.FromDateTime(r.ReadAt.ToOffset(Ist).DateTime))
            .Select(g => new DailyReadingDto
            {
                Date = g.Key,
                ReadingKwh = g.Last().RegisterKwh,      // register at the end of the day
                ConsumptionKwh = g.Sum(r => r.ConsumptionKwh),  // the whole day's consumption
            })
            .ToList();
    }

    public async Task<IReadOnlyList<HourlyReadingDto>?> GetHourlyAsync(int meterId, DateOnly date, CancellationToken ct,
        DateTimeOffset? through = null)
    {
        if (!await meters.Project().AnyAsync(m => m.Id == meterId, ct))
        {
            return null;
        }

        var start = IstMidnightUtc(date);
        var end = IstMidnightUtc(date.AddDays(1));

        var rows = await ChartReadings(meterId, start, end, through)
            .OrderBy(r => r.ReadAt)
            .Select(r => new { r.ReadAt, r.RegisterKwh, r.ConsumptionKwh })
            .ToListAsync(ct);

        return rows
            .Select(g => new HourlyReadingDto
            {
                Hour = g.ReadAt.ToOffset(Ist).Hour,
                ReadingKwh = g.RegisterKwh,      // register at the end of the day
                ConsumptionKwh = g.ConsumptionKwh,  // the whole day's consumption
            })
            .ToList();
    }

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
