using Mdms.Api.Features.Meters;
using Mdms.Api.Features.Zones;
using Mdms.Contracts.Consumption;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Consumption;

/// <summary>
/// Today's cumulative consumption (India day) for one meter, the caller's meters, a zone or every zone.
/// Read-only: it sums each reading's interval ConsumptionKwh (never the lifetime RegisterKwh) in SQL,
/// per zone and five-minute window, and adds the windows up in order for the cumulative line.
/// The meter scope is MeterQueries.InScope (the token decides: customer = own meters, zone admin = own zone).
/// </summary>
public sealed class TodayConsumptionQueries(MdmsDbContext db, MeterQueries meters, ZoneQueries zones, TimeProvider clock)
{
    public const int BucketMinutes = 5;
    private const int BucketsPerHour = 60 / BucketMinutes;
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    /// <summary>The meters the caller may see (customer: own meters, zone admin: own zone, enterprise: all).</summary>
    public async Task<TodayConsumptionDto> GetForCallerAsync(CancellationToken ct)
    {
        var day = Today();
        var rows = await WindowsAsync(meters.InScope(), day, ct);
        return Series(day, rows.Windows, rows.MetersByZone.Values.Sum());
    }

    /// <summary>One meter; null when it does not exist or is outside the caller's scope.</summary>
    public async Task<TodayConsumptionDto?> GetMeterAsync(int meterId, CancellationToken ct)
    {
        var meter = meters.InScope().Where(m => m.MeterId == meterId);
        if (!await meter.AnyAsync(ct)) return null;
        var day = Today();
        var rows = await WindowsAsync(meter, day, ct);
        return Series(day, rows.Windows, rows.MetersByZone.Values.Sum());
    }

    /// <summary>One zone; null when it does not exist or is outside the caller's scope.</summary>
    public async Task<TodayConsumptionDto?> GetZoneAsync(int zoneId, CancellationToken ct)
    {
        if (!await zones.Project().AnyAsync(z => z.Id == zoneId, ct)) return null;
        var day = Today();
        var rows = await WindowsAsync(meters.InScope().Where(m => m.ZoneId == zoneId), day, ct);
        return Series(day, rows.Windows, rows.MetersByZone.Values.Sum());
    }

    /// <summary>
    /// Every zone (also new zones and zones without readings) plus the enterprise total, from the
    /// same two queries, so the enterprise figures always equal the sum of the zones.
    /// </summary>
    public async Task<TodayConsumptionByZoneDto> GetByZoneAsync(CancellationToken ct)
    {
        var day = Today();
        var rows = await WindowsAsync(meters.InScope(), day, ct);
        var zoneList = await zones.Project()
            .OrderBy(z => z.Name)
            .Select(z => new { z.Id, z.Name, z.Status })
            .ToListAsync(ct);

        var byZone = rows.Windows.ToLookup(w => w.ZoneId);
        return new TodayConsumptionByZoneDto
        {
            Enterprise = Series(day, rows.Windows, rows.MetersByZone.Values.Sum()),
            Zones = zoneList.Select(z => new ZoneTodayConsumptionDto
            {
                ZoneId = z.Id,
                ZoneName = z.Name,
                Status = z.Status,
                Consumption = Series(day, byZone[z.Id], rows.MetersByZone.GetValueOrDefault(z.Id)),
            }).ToList(),
        };
    }

    internal sealed record IstDay(DateOnly Date, DateTimeOffset StartUtc, DateTimeOffset EndUtc, DateTimeOffset Now);

    /// <summary>The current India calendar day: [00:00 IST, next 00:00 IST), as UTC instants.</summary>
    internal IstDay Today()
    {
        var now = clock.GetUtcNow();
        var date = DateOnly.FromDateTime(now.ToOffset(Ist).DateTime);
        var start = new DateTimeOffset(date.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();
        return new IstDay(date, start, start.AddDays(1), now);
    }

    internal sealed record Window(int ZoneId, int Bucket, decimal Kwh, int Readings, DateTimeOffset LastReadAt);

    private async Task<(List<Window> Windows, Dictionary<int, int> MetersByZone)> WindowsAsync(
        IQueryable<Meter> scope, IstDay day, CancellationToken ct)
    {
        var meterIds = scope.Select(m => m.MeterId);
        var start = day.StartUtc;
        var end = day.EndUtc;
        var today = db.MeterReadings
            .AsNoTracking()
            .Where(r => meterIds.Contains(r.MeterId) && r.ReadAt >= start && r.ReadAt < end);

        // Same IST shift as ConsumptionQueries; hour and minute/5 identify the window within the day.
        var windows = await today
            .GroupBy(r => new
            {
                r.Meter.ZoneId,
                Hour = r.ReadAt.UtcDateTime.AddMinutes(Ist.TotalMinutes).Hour,
                Slot = r.ReadAt.UtcDateTime.AddMinutes(Ist.TotalMinutes).Minute / BucketMinutes,
            })
            .Select(g => new
            {
                g.Key.ZoneId,
                g.Key.Hour,
                g.Key.Slot,
                Kwh = g.Sum(r => r.ConsumptionKwh),
                Readings = g.Count(),
                LastReadAt = g.Max(r => r.ReadAt),
            })
            .ToListAsync(ct);

        var metersByZone = await today
            .GroupBy(r => r.Meter.ZoneId)
            .Select(g => new { ZoneId = g.Key, Meters = g.Select(r => r.MeterId).Distinct().Count() })
            .ToDictionaryAsync(x => x.ZoneId, x => x.Meters, ct);

        return (windows
            .Select(w => new Window(w.ZoneId, w.Hour * BucketsPerHour + w.Slot, w.Kwh, w.Readings, w.LastReadAt))
            .ToList(), metersByZone);
    }

    /// <summary>Adds the windows up in time order; the last cumulative value equals the total.</summary>
    internal static TodayConsumptionDto Series(IstDay day, IEnumerable<Window> windows, int reportingMeters)
    {
        var dayStart = day.StartUtc.ToOffset(Ist);
        var points = new List<TodayConsumptionPointDto>();
        decimal running = 0m;
        int readings = 0;
        DateTimeOffset? last = null;

        foreach (var bucket in windows.GroupBy(w => w.Bucket).OrderBy(g => g.Key))
        {
            decimal kwh = bucket.Sum(w => w.Kwh);
            int count = bucket.Sum(w => w.Readings);
            var lastInBucket = bucket.Max(w => w.LastReadAt);
            running += kwh;
            readings += count;
            if (last is null || lastInBucket > last) last = lastInBucket;
            points.Add(new TodayConsumptionPointDto(dayStart.AddMinutes(bucket.Key * BucketMinutes), kwh, running, count));
        }

        return new TodayConsumptionDto
        {
            Date = day.Date,
            BucketMinutes = BucketMinutes,
            AsOf = day.Now.ToOffset(Ist),
            TotalConsumptionKwh = running,
            ReportingMeterCount = reportingMeters,
            ReadingCount = readings,
            LastReadingAt = last?.ToUniversalTime(),
            Points = points,
        };
    }
}
