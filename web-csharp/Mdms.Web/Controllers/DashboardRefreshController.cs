using Mdms.Contracts.Readings;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Zone;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

[ApiController]
[DashboardRefresh]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class DashboardRefreshController(DashboardsApiClient dashboards, MetersApiClient meters, TimeProvider clock) : ControllerBase
{
    [HttpGet("/enterprise/dashboard/refresh")]
    [Authorize(Policy = Policies.Enterprise)]
    public async Task<IActionResult> Enterprise(CancellationToken ct)
    {
        var summary = await dashboards.EnterpriseAsync(ct);
        return Ok(new
        {
            summary.TotalZones, summary.ActiveZones, summary.TotalMeters, summary.ActiveMeters,
            summary.UnresolvedAlerts, summary.CriticalAlerts, summary.UnresolvedCriticalByZone,
            ConsumptionChart = new
            {
                Labels = summary.AverageDailyByZone.Select(z => z.ZoneName),
                Values = summary.AverageDailyByZone.Select(z => z.AvgDailyKwh),
                HasReadings = summary.AverageDailyByZone.Any(z => z.AvgDailyKwh > 0)
            },
            RecentCritical = summary.RecentCriticalAlerts.Select(a => new
            {
                a.Id, a.Type,
                Detail = $"{a.MeterNumber} · {a.ZoneName} · {Format.DateTime(a.CreatedAt)}"
            }),
            ServerTime = clock.GetUtcNow()
        });
    }

    [HttpGet("/zone/dashboard/refresh")]
    [Authorize(Policy = Policies.ZoneAdmin)]
    public async Task<IActionResult> Zone(CancellationToken ct, [FromQuery] string? range = null)
    {
        if (User.ZoneId() is not int zoneId || zoneId <= 0) return Forbid();
        var summary = await dashboards.ZoneAsync(zoneId, ct);
        var chart = ConsumptionCharts.ZoneDashboard(summary, range == ConsumptionPeriod.Month);
        return Ok(new
        {
            summary.TotalMeters, summary.ActiveMeters, summary.PendingAlerts, summary.CriticalAlerts,
            summary.MetersWithCriticalAlerts, summary.ChangePercent, summary.ThisMonthAvgKwhPerMeter, summary.BaselineAvgKwhPerMeter,
            ConsumptionChart = new { chart.Labels, chart.Series[0].Values, chart.Live!.HasReadings },
            MeterAlerts = summary.MeterAlerts?.ToDictionary(a => a.MeterId, a => new
            {
                a.OpenCritical, a.AcknowledgedCritical, a.Warnings,
                LatestAlert = MeterMapViewModel.AlertPreview(a.LatestAlert)
            }),
            ServerTime = clock.GetUtcNow()
        });
    }

    [HttpGet("/meters/{meterId:int:min(1)}/readings/latest")]
    [Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin + "," + Roles.Customer)]
    public async Task<IActionResult> LatestReadings(int meterId, [FromQuery] LatestReadingsQuery query, CancellationToken ct) =>
        Ok(await meters.LatestReadingsAsync(meterId, query, ct));

    // Today's cumulative consumption charts (_TodayConsumption, js/today-consumption.js). The browser
    // polls these every 10 s; the API checks the scope from the token in the cookie, never from the URL.

    /// <summary>A customer's meters, a zone admin's zone, or the whole enterprise.</summary>
    [HttpGet("/consumption/today")]
    [Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin + "," + Roles.Customer)]
    public async Task<IActionResult> TodayConsumption(CancellationToken ct) =>
        Ok(await dashboards.TodayConsumptionAsync(ct));

    [HttpGet("/enterprise/consumption/today/by-zone")]
    [Authorize(Policy = Policies.Enterprise)]
    public async Task<IActionResult> TodayConsumptionByZone(CancellationToken ct) =>
        Ok(await dashboards.TodayConsumptionByZoneAsync(ct));

    [HttpGet("/enterprise/zones/{zoneId:int:min(1)}/consumption/today")]
    [Authorize(Policy = Policies.Enterprise)]
    public async Task<IActionResult> ZoneTodayConsumption(int zoneId, CancellationToken ct) =>
        Ok(await dashboards.ZoneTodayConsumptionAsync(zoneId, ct));

    [HttpGet("/meters/{meterId:int:min(1)}/consumption/today")]
    [Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin + "," + Roles.Customer)]
    public async Task<IActionResult> MeterTodayConsumption(int meterId, CancellationToken ct) =>
        Ok(await meters.TodayConsumptionAsync(meterId, ct));
}
