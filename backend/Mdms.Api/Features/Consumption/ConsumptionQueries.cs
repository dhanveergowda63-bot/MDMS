using Mdms.Api.Features.Zones;
using Mdms.Contracts.Common;
using Mdms.Contracts.Consumption;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;
namespace Mdms.Api.Features.Consumption;

public sealed class ConsumptionQueries(MdmsDbContext db, ZoneQueries zones)
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();
    public async Task<IReadOnlyList<ZoneDailyConsumptionDto>?> GetZoneDailyAsync(int zoneId, DateOnly from, DateOnly to, CancellationToken ct)
    {
        if (!await zones.Project().AnyAsync(z => z.Id == zoneId, ct))
        {
            return null;
        }

        var start = IstMidnightUtc(from);
        var end = IstMidnightUtc(to.AddDays(1));

        // Keep the existing IST day and rounding rules while returning only daily aggregates from SQL.
        var days = await db.MeterReadings
            .AsNoTracking()
            .Where(r => r.Meter.ZoneId == zoneId && r.ReadAt >= start && r.ReadAt < end)
            .GroupBy(r => DateOnly.FromDateTime(r.ReadAt.UtcDateTime.AddMinutes(Ist.TotalMinutes)))
            .Select(g => new
            {
                Date = g.Key,
                Total = g.Sum(r => r.ConsumptionKwh),
                Meters = g.Select(r => r.MeterId).Distinct().Count(),
            })
            .OrderBy(d => d.Date)
            .ToListAsync(ct);

        return days
            .Select(d => new ZoneDailyConsumptionDto
            {
                Date = d.Date,
                TotalKwh = d.Total,
                MeterCount = d.Meters,
                AvgKwhPerMeter = Math.Round(d.Total / d.Meters, 2),
            })
            .ToList();
    }

    /// <summary>The zone's consumption per hour of one India day; only hours with readings are returned.</summary>
    public async Task<IReadOnlyList<ZoneHourlyConsumptionDto>?> GetZoneHourlyAsync(int zoneId, DateOnly date, CancellationToken ct)
    {
        if (!await zones.Project().AnyAsync(z => z.Id == zoneId, ct))
        {
            return null;
        }

        var start = IstMidnightUtc(date);
        var end = IstMidnightUtc(date.AddDays(1));

        var rows = await db.MeterReadings
            .AsNoTracking()
            .Where(r => r.Meter.ZoneId == zoneId && r.ReadAt >= start && r.ReadAt < end)
            .Select(r => new { r.ReadAt, r.ConsumptionKwh, r.MeterId })
            .ToListAsync(ct);

        return rows
            .GroupBy(r => r.ReadAt.ToOffset(Ist).Hour)
            .OrderBy(g => g.Key)
            .Select(g => new ZoneHourlyConsumptionDto
            {
                Hour = g.Key,
                TotalKwh = g.Sum(r => r.ConsumptionKwh),
                MeterCount = g.Select(r => r.MeterId).Distinct().Count(),
            })
            .ToList();
    }
}
