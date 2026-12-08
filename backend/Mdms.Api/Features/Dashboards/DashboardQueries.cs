using Mdms.Contracts.Dashboards;
using Mdms.Api.Features.Meters;
using Mdms.Api.Features.Bills;
using Mdms.Api.Features.Readings;
using Mdms.Api.Features.Consumption;
using Mdms.Api.Features.Alerts;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Mdms.Contracts.Consumption;
using Mdms.Api.Features.Users;
using Mdms.Api.Features.Zones;

namespace Mdms.Api.Features.Dashboards;

public sealed class DashboardQueries(MdmsDbContext db, UserQueries users, ZoneQueries zones, AlertQueries alerts, MeterQueries meters, BillQueries bills, ReadingQueries readings, ConsumptionQueries consumption)
{
    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public async Task<CustomerDashboardDto?> GetCustomerAsync(int customerId, CancellationToken ct)
    {
        // 1. The customer's name; null when there is no such customer -> 404.
        var name = await users.Project()
            .Where(u => u.Id == customerId && u.Role == RoleValues.Customer)
            .Select(u => u.Name)
            .FirstOrDefaultAsync(ct);
        if (name is null)
        {
            return null;
        }

        // 2. The meter: active ones first, then by id.
        var meter = await meters.Project()
            .Where(m => m.OwnerId == customerId)
            .OrderBy(m => m.Status == MeterStatus.Active ? 0 : 1)
            .ThenBy(m => m.Id)
            .FirstOrDefaultAsync(ct);

        // 3. This month's usage, up to the newest reading.
        DateOnly? latest = null;
        decimal monthKwh = 0;
        if (meter?.LastReadingAt is not null)
        {
            latest = DateOnly.FromDateTime(meter.LastReadingAt.Value.ToOffset(Ist).DateTime);
            var monthStart = new DateOnly(latest.Value.Year, latest.Value.Month, 1);   // 1st day of latest's month
            var days = await readings.GetDailyAsync(meter.Id, monthStart, latest.Value, ct);
            monthKwh = days?.Sum(d => d.ConsumptionKwh) ?? 0;   // sum of ConsumptionKwh over days
        }

        // 4. Bills of this customer.
        var customerBills = bills.Project().Where(b => b.CustomerId == customerId);

        var current = await customerBills
            .OrderByDescending(b => b.Month)
            .FirstOrDefaultAsync(ct);

        var lastPaid = await customerBills
            .Where(b => b.Status == BillStatus.Paid)
            .OrderByDescending(b => b.PaidOn)
            .FirstOrDefaultAsync(ct);

        var unpaid = customerBills.Where(b => b.Status != BillStatus.Paid);
        int unpaidCount = await unpaid.CountAsync(ct);
        decimal unpaidAmount = await unpaid.SumAsync(b => b.Amount, ct);

        return new CustomerDashboardDto
        {
            CustomerId = customerId,
            CustomerName = name,
            Meter = meter,
            LatestReadingDate = latest,
            MonthToDateKwh = monthKwh,
            CurrentBill = current,
            LastPaidBill = lastPaid,
            UnpaidCount = unpaidCount,
            UnpaidAmount = unpaidAmount
        };
    }

    public async Task<ZoneDashboardDto?> GetZoneAsync(int zoneId, CancellationToken ct)
    {
        var name = await zones.Project()
            .Where(z => z.Id == zoneId)
            .Select(z => z.Name)
            .FirstOrDefaultAsync(ct);   // like the customer's name: db.Zones, Where ZoneId, Select Name
        if(name is null)
        {
            return null;
        }
        // 2. Counts.
        var zoneMeters = db.Meters.Where(m => m.ZoneId == zoneId);
        int total = await zoneMeters.CountAsync(ct);
        int active = await zoneMeters.CountAsync(m => m.Status == MeterStatus.Active, ct);
        var meterAlerts = await GetZoneMeterAlertsAsync(zoneId, ct);

        // 3. The last 90 days that have data.
        var lastReadAt = await db.MeterReadings
            .Where(r => r.Meter.ZoneId == zoneId)
            .MaxAsync(r => (DateTimeOffset?)r.ReadAt, ct);

        IReadOnlyList<ZoneDailyConsumptionDto> history = [];
        if (lastReadAt is not null)
        {
            var lastDay = DateOnly.FromDateTime(lastReadAt.Value.ToOffset(Ist).DateTime);
            history = await consumption.GetZoneDailyAsync(zoneId, lastDay.AddDays(-89), lastDay, ct) ?? [];
        }

        // 4. This month vs the days before it.
        decimal? thisMonth = null, baseline = null, change = null;
        if (history.Count > 0)
        {
            var last = history[^1].Date;
            var current = history.Where(d => d.Date.Year == last.Year && d.Date.Month == last.Month).ToList();
            var before = history.Where(d => !(d.Date.Year == last.Year && d.Date.Month == last.Month)).ToList();
            if (before.Count > 0)
            {
                thisMonth = Math.Round(current.Average(d => d.AvgKwhPerMeter), 2);
                baseline = Math.Round(before.Average(d => d.AvgKwhPerMeter), 2);
                if (baseline != 0)
                {
                    change = Math.Round((thisMonth.Value - baseline.Value) / baseline.Value * 100, 1);
                }
            }
        }

        return new ZoneDashboardDto
        {
            ZoneId = zoneId, 
            ZoneName = name, 
            TotalMeters = total, 
            ActiveMeters = active, 
            PendingAlerts = meterAlerts.Sum(a => a.UnresolvedAlerts),
            CriticalAlerts = meterAlerts.Sum(a => a.OpenCritical + a.AcknowledgedCritical),
            MetersWithCriticalAlerts = meterAlerts.Count(a => a.OpenCritical > 0 || a.AcknowledgedCritical > 0),
            MeterAlerts = meterAlerts,
            ThisMonthAvgKwhPerMeter = thisMonth, 
            BaselineAvgKwhPerMeter = baseline, 
            ChangePercent = change, 
            History = history
        };
    }

    public async Task<IReadOnlyList<ZoneMeterAlertDto>> GetZoneMeterAlertsAsync(int zoneId, CancellationToken ct) =>
        await alerts.Unresolved()
            .Where(a => a.Meter.ZoneId == zoneId)
            .GroupBy(a => a.MeterId)
            .Select(g => new ZoneMeterAlertDto
            {
                MeterId = g.Key,
                UnresolvedAlerts = g.Count(),
                OpenCritical = g.Count(a => a.Severity == AlertSeverity.Critical && a.Status == AlertStatus.Open),
                AcknowledgedCritical = g.Count(a => a.Severity == AlertSeverity.Critical && a.Status == AlertStatus.Acknowledged),
                Warnings = g.Count(a => a.Severity == AlertSeverity.Warning),
                LatestAlert = g.OrderByDescending(a => a.CreatedAt).ThenByDescending(a => a.AlertId)
                    .Select(a => new LatestMeterAlertDto(a.Type, a.Message, a.Severity, a.Status, a.CreatedAt))
                    .FirstOrDefault(),
            })
            .ToListAsync(ct);

    public async Task<EnterpriseDashboardDto> GetEnterpriseAsync(CancellationToken ct, bool includeConsumption = true)
    {
        // 1. Counts.
        var meterCounts = await db.Meters.GroupBy(_ => 1)
            .Select(g => new { Total = g.Count(), Active = g.Count(m => m.Status == MeterStatus.Active) })
            .SingleOrDefaultAsync(ct);
        var byZone = await alerts.Unresolved().GroupBy(a => a.Meter.ZoneId)
            .Select(g => new { ZoneId = g.Key, Total = g.Count(), Critical = g.Count(a => a.Severity == AlertSeverity.Critical) })
            .ToDictionaryAsync(g => g.ZoneId, ct);

        // 2. The 5 newest unresolved critical alerts.
        var recent = await alerts.Project(alerts.UnresolvedCritical())
            .OrderByDescending(a => a.CreatedAt)
            .ThenByDescending(a => a.Id)
            .Take(5)
            .ToListAsync(ct);

        // 3. kWh per zone over the last 30 days with data, summed in SQL.
        var totals = new Dictionary<int, decimal>();
        if (includeConsumption && await db.MeterReadings.MaxAsync(r => (DateTimeOffset?)r.ReadAt, ct) is { } lastReadAt)
        {
            var lastDay = DateOnly.FromDateTime(lastReadAt.ToOffset(Ist).DateTime);
            var start = IstMidnightUtc(lastDay.AddDays(-29));
            var end = IstMidnightUtc(lastDay.AddDays(1));

            totals = await db.MeterReadings
                .Where(r => r.ReadAt >= start && r.ReadAt < end)
                .GroupBy(r => r.Meter.ZoneId)
                .Select(g => new { ZoneId = g.Key, Total = g.Sum(r => r.ConsumptionKwh) })
                .ToDictionaryAsync(x => x.ZoneId, x => x.Total, ct);
        }

        // Every zone, also those without readings (0).
        var zones = await db.Zones
            .OrderBy(z => z.Name)
            .Select(z => new { z.ZoneId, z.Name, z.Status })
            .ToListAsync(ct);

        var averages = includeConsumption ? zones
            .Select(z => new ZoneAverageDto
            {
                ZoneId = z.ZoneId,
                ZoneName = z.Name,
                AvgDailyKwh = Math.Round(totals.GetValueOrDefault(z.ZoneId) / 30, 1),
            })
            .ToList() : [];

        return new EnterpriseDashboardDto
        {
            TotalZones = zones.Count,
            TotalMeters = meterCounts?.Total ?? 0,
            ActiveMeters = meterCounts?.Active ?? 0,
            ActiveZones = zones.Count(z => z.Status == ActiveStatus.Active),
            UnresolvedAlerts = byZone.Values.Sum(a => a.Total),
            CriticalAlerts = byZone.Values.Sum(a => a.Critical),
            UnresolvedCriticalByZone = zones.ToDictionary(z => z.ZoneId, z => byZone.GetValueOrDefault(z.ZoneId)?.Critical ?? 0),
            AverageDailyByZone = averages,
            RecentCriticalAlerts = recent,
        };
    }
}
