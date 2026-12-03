using Mdms.Api.Features.Meters;
using Mdms.Contracts.Readings;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Readings;


public sealed class ReadingQueries(MdmsDbContext db, MeterQueries meters)
{     

    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();

    
    public async Task<IReadOnlyList<DailyReadingDto>?> GetDailyAsync(
        int meterId, DateOnly from, DateOnly to, CancellationToken ct)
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
        var rows = await db.MeterReadings
            .AsNoTracking()
            .Where(r => r.MeterId == meterId && r.ReadAt >= start && r.ReadAt < end)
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

    public async Task<IReadOnlyList<HourlyReadingDto>?> GetHourlyAsync(int meterId, DateOnly date, CancellationToken ct)
    {
        if (!await meters.Project().AnyAsync(m => m.Id == meterId, ct))
        {
            return null;
        }

        var start = IstMidnightUtc(date);
        var end = IstMidnightUtc(date.AddDays(1));

        var rows = await db.MeterReadings
            .AsNoTracking()
            .Where(r => r.MeterId == meterId && r.ReadAt >= start && r.ReadAt < end)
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
}