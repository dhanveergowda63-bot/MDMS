using Mdms.Contracts.Alerts;
using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Enterprise;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>The enterprise admin's pages: the whole organisation, every zone.</summary>
[Authorize(Policy = Policies.Enterprise)]
[Route("enterprise")]
public sealed class EnterpriseController(
    ZonesApiClient zones,
    MetersApiClient meters,
    UsersApiClient users,
    AlertsApiClient alerts,
    AuditLogsApiClient auditLogs,
    SettingsApiClient settings,
    TimeProvider clock,
    ConsumptionCharts consumption) : Controller
{
    private const int PageSize = 10;

    [HttpGet("")]
    [HttpGet("dashboard")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var zonesTask = ReadDashboardAsync(() => zones.AllAsync(ct));
        var metersTask = ReadDashboardAsync(() => meters.CountAsync(ct: ct));
        var activeMetersTask = ReadDashboardAsync(() => meters.CountAsync(status: "Active", ct: ct));
        var criticalTask = ReadDashboardAsync(() => alerts.CountAsync(severity: "Critical", unresolved: true, ct: ct));
        var customersTask = ReadDashboardAsync(() => users.CountAsync(role: Roles.Customer, ct: ct));
        var recentTask = ReadDashboardAsync(() => alerts.ListAsync(
            new AlertListQuery { Severity = "Critical", Sort = "-createdAt", PageSize = 5 }, ct));
        await Task.WhenAll(zonesTask, metersTask, activeMetersTask, criticalTask, customersTask, recentTask);

        var (zoneRows, zoneError) = zonesTask.Result;
        var allZones = zoneRows ?? [];
        var (meterCount, meterError) = metersTask.Result;
        var (activeMeters, activeMeterError) = activeMetersTask.Result;
        var (customerCount, customerError) = customersTask.Result;
        var (criticalCount, criticalError) = criticalTask.Result;
        var (recent, recentError) = recentTask.Result;
        var cards = new List<StatCardViewModel>
        {
            new("Zones", CountLabel(allZones.Count, zoneError), zoneError ?? $"{allZones.Count(z => z.Status == "Active")} active", "primary", "map"),
            new("Meters", CountLabel(meterCount, meterError), meterError ?? activeMeterError ?? $"{activeMeters} active", "neutral", "gauge"),
            new("Customers", CountLabel(customerCount, customerError), customerError ?? "across all zones", "neutral", "users"),
            new("Critical alerts", CountLabel(criticalCount, criticalError), criticalError ?? "open or acknowledged",
                criticalCount > 0 ? "danger" : "neutral", "alert"),
        };
        var chart = new BarChartViewModel("Meters per zone", "Total meters in each zone",
            allZones.Select(z => new ChartPoint(z.Name, z.TotalMeters)).ToList(), "meters");
        return View(new EnterpriseDashboardViewModel(cards, chart, recent?.Items ?? [], allZones,
            ZoneMapViewModel.FromZones(allZones, zoneError), recentError));
    }

    [HttpGet("dashboard/map-zones")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MapZones(CancellationToken ct)
    {
        var (rows, error) = await ReadDashboardAsync(() => zones.AllAsync(ct));
        return error is null ? Json(ZoneMapViewModel.FromZones(rows ?? []).Markers)
            : Problem(detail: error, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    [HttpGet("dashboard/map-statistics")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MapStatistics(int zoneId, CancellationToken ct)
    {
        if (zoneId < 1) return BadRequest();
        var consumptionTask = ReadDashboardAsync(() => MapConsumptionAsync(zoneId, ct));
        var alertsTask = ReadDashboardAsync(() => alerts.ListAsync(new AlertListQuery
        {
            ZoneId = zoneId, Severity = "Critical", Status = "Open", PageSize = 1
        }, ct));
        await Task.WhenAll(consumptionTask, alertsTask);
        var (consumption, consumptionError) = consumptionTask.Result;
        var (openAlerts, alertsError) = alertsTask.Result;
        return Json(new ZoneMapStatisticsViewModel(consumption, consumptionError, openAlerts?.TotalCount, alertsError));
    }

    private async Task<ZoneMapConsumptionViewModel> MapConsumptionAsync(int zoneId, CancellationToken ct)
    {
        var latest = await meters.LatestDayAsync(null, ct);
        if (latest is not { } day) return new(null, null);
        var readings = await zones.ConsumptionAsync(zoneId, new DateOnly(day.Year, day.Month, 1), day, ct);
        return new(day.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
            readings.Count == 0 ? null : readings.Sum(row => row.TotalKwh));
    }

    private static async Task<(T? Data, string? Error)> ReadDashboardAsync<T>(Func<Task<T>> read)
    {
        try { return (await read(), null); }
        catch (ApiException ex) when (ex is not ApiUnauthorizedException and not ApiForbiddenException)
        {
            return (default, ex.Message);
        }
    }

    private static string CountLabel(int count, string? error) => error is null ? Format.Number(count) : Format.Empty;

    [HttpGet("zones")]
    public async Task<IActionResult> Zones(int page = 1, string? search = null, string? status = null, string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.UserStatus));
        sort = UrlState.Allowed(sort, "name", "-name", "totalMeters", "-totalMeters") ?? "name";
        search = Trim(search);
        var result = await zones.ListAsync(new ZoneListQuery { Search = search, Status = status, Sort = sort, Page = Math.Max(1, page), PageSize = PageSize }, ct);
        return View(new ZonesViewModel(result, search, status, sort));
    }

    [HttpGet("zones/{id:int:min(1)}")]
    public async Task<IActionResult> ZoneDetails(int id, int page = 1, CancellationToken ct = default)
    {
        var zoneTask = zones.GetAsync(id, ct);
        var metersTask = meters.ListAsync(new MeterListQuery { ZoneId = id, Sort = "meterNumber", Page = Math.Max(1, page), PageSize = PageSize }, ct);
        var adminsTask = users.ListAsync(new UserListQuery { ZoneId = id, Role = Roles.ZoneAdmin, PageSize = 10 }, ct);
        var openTask = alerts.CountAsync(id, unresolved: true, ct: ct);
        var criticalTask = alerts.CountAsync(id, "Critical", true, ct);
        await Task.WhenAll(zoneTask, metersTask, adminsTask, openTask, criticalTask);

        var zone = zoneTask.Result;
        var cards = new List<StatCardViewModel>
        {
            new("Meters", Format.Number(zone.TotalMeters), null, "primary", "gauge"),
            new("Users", Format.Number(zone.TotalUsers), null, "neutral", "users"),
            new("Open alerts", Format.Number(openTask.Result), null, openTask.Result > 0 ? "warning" : "success", "bell"),
            new("Critical alerts", Format.Number(criticalTask.Result), "open", criticalTask.Result > 0 ? "danger" : "success", "alert"),
        };
        return View(new ZoneDetailsViewModel(zone, cards, metersTask.Result, adminsTask.Result.Items));
    }

    [HttpGet("meters")]
    public async Task<IActionResult> Meters(int page = 1, string? search = null, int? zoneId = null, string? status = null,
        string? tariff = null, string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.MeterStatus));
        tariff = UrlState.Allowed(tariff, FilterOptions.Values(FilterOptions.Tariff));
        sort = UrlState.Allowed(sort, "meterNumber", "-lastReadingAt", "status") ?? "meterNumber";
        search = Trim(search);

        var zonesTask = ZoneOptionsAsync(ct);
        var listTask = meters.ListAsync(new MeterListQuery
        {
            ZoneId = zoneId, Status = status, TariffCategory = tariff, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zonesTask, listTask);
        return View(new EnterpriseMetersViewModel(listTask.Result, zonesTask.Result, search, zoneId, status, tariff, sort));
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users(int page = 1, string? search = null, string? role = null, string? status = null,
        int? zoneId = null, string? sort = null, int? year = null, CancellationToken ct = default)
    {
        role = UrlState.Allowed(role, Roles.All);
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.UserStatus));
        sort = UrlState.Allowed(sort, "name", "-createdAt") ?? "name";
        search = Trim(search);

        int thisYear = clock.GetLocalNow().Year;
        int[] years = Enumerable.Range(0, 5).Select(i => thisYear - i).ToArray();
        int chosenYear = year is int y && years.Contains(y) ? y : thisYear;

        var zonesTask = ZoneOptionsAsync(ct);
        var statsTask = users.StatsAsync(chosenYear, ct);
        var listTask = users.ListAsync(new UserListQuery
        {
            Role = role, Status = status, ZoneId = zoneId, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zonesTask, statsTask, listTask);

        var donut = new DonutViewModel("Active and deactivated users", $"At the end of {chosenYear}",
            [new("Active", statsTask.Result.Active, "success"), new("Deactivated", statsTask.Result.Deactivated, "danger")]);
        return View(new EnterpriseUsersViewModel(listTask.Result, zonesTask.Result, donut, chosenYear, years, search, role, status, zoneId, sort));
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Reports(string? range = null, CancellationToken ct = default)
    {
        var allZonesTask = zones.AllAsync(ct);
        var latestTask = meters.LatestDayAsync(null, ct);
        await Task.WhenAll(allZonesTask, latestTask);
        var allZones = allZonesTask.Result;
        var period = ConsumptionPeriod.Create(range, ConsumptionCharts.AnchorDay(latestTask.Result));

        // Consumption by zone: one line per zone that has meters (one API request per zone).
        var usageTasks = allZones.Where(z => z.TotalMeters > 0)
            .Select(async z => new ChartSeries(z.Name, await consumption.ZoneAsync(z.Id, period, ct))).ToList();
        var rowTasks = allZones.Select(async z => new ZoneComparisonRow(
            z,
            await alerts.CountAsync(z.Id, unresolved: true, ct: ct),
            await alerts.CountAsync(z.Id, "Critical", true, ct))).ToList();
        var rows = await Task.WhenAll(rowTasks);
        var usage = new TimeChartViewModel("Consumption by zone", "All meters of each zone added up", period, "line",
            await Task.WhenAll(usageTasks));

        var cards = new List<StatCardViewModel>
        {
            new("Zones", Format.Number(allZones.Count), null, "primary", "map"),
            new("Meters", Format.Number(allZones.Sum(z => z.TotalMeters)), null, "neutral", "gauge"),
            new("Users", Format.Number(allZones.Sum(z => z.TotalUsers)), "in zones", "neutral", "users"),
            new("Open alerts", Format.Number(rows.Sum(r => r.OpenAlerts)), $"{rows.Sum(r => r.CriticalAlerts)} critical", "warning", "bell"),
        };
        var meterChart = new BarChartViewModel("Meters per zone", "Compare the size of each zone",
            allZones.Select(z => new ChartPoint(z.Name, z.TotalMeters)).ToList(), "meters");
        var alertChart = new BarChartViewModel("Open alerts per zone", "Alerts that are not resolved yet",
            rows.Select(r => new ChartPoint(r.Zone.Name, r.OpenAlerts)).ToList(), "alerts");
        return View(new EnterpriseReportsViewModel(cards, meterChart, alertChart, rows, usage));
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(int page = 1, string? search = null, int? zoneId = null, string? severity = null,
        string? status = null, string? sort = null, CancellationToken ct = default)
    {
        severity = UrlState.Allowed(severity, FilterOptions.Values(FilterOptions.Severity));
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.AlertStatus));
        sort = UrlState.Allowed(sort, "createdAt", "-createdAt") ?? "-createdAt";
        search = Trim(search);

        var zonesTask = ZoneOptionsAsync(ct);
        var listTask = alerts.ListAsync(new AlertListQuery
        {
            ZoneId = zoneId, Severity = severity, Status = status, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zonesTask, listTask);
        return View(new EnterpriseAlertsViewModel(listTask.Result, zonesTask.Result, search, zoneId, severity, status, sort));
    }

    [HttpGet("audit-logs")]
    public async Task<IActionResult> AuditLogs(int page = 1, string? search = null, string? status = null,
        DateOnly? from = null, DateOnly? to = null, string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.AuditStatus));
        sort = UrlState.Allowed(sort, "loggedAt", "-loggedAt") ?? "-loggedAt";
        search = Trim(search);
        if (from is DateOnly f && to is DateOnly t && f > t) (from, to) = (to, from); // keep the range the right way round

        var result = await auditLogs.ListAsync(new AuditLogListQuery
        {
            Search = search, Status = status, From = from, To = to, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        return View(new AuditLogsViewModel(result, search, status, from, to, sort));
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        var s = await settings.EnterpriseAsync(ct);
        return View(new EnterpriseSettingsForm
        {
            MeterReadingsMonths = s.DataRetention.MeterReadingsMonths,
            AlertsMonths = s.DataRetention.AlertsMonths,
            AutoLogoutMinutes = s.Policies.AutoLogoutMinutes,
            AuditLogRetentionDays = s.Policies.AuditLogRetentionDays,
            TimeZone = s.Localisation.TimeZone,
            DefaultLanguage = s.Localisation.DefaultLanguage,
            Currency = s.Localisation.Currency,
            Email = s.NotificationDefaults.Email,
            Sms = s.NotificationDefaults.Sms,
            InApp = s.NotificationDefaults.InApp,
        });
    }

    [HttpPost("settings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings(EnterpriseSettingsForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(form);
        try
        {
            await settings.SaveEnterpriseAsync(new Mdms.Contracts.Settings.UpdateEnterpriseSettingsRequest
            {
                MeterReadingsMonths = form.MeterReadingsMonths!.Value,
                AlertsMonths = form.AlertsMonths!.Value,
                AutoLogoutMinutes = form.AutoLogoutMinutes!.Value,
                AuditLogRetentionDays = form.AuditLogRetentionDays!.Value,
                TimeZone = form.TimeZone,
                DefaultLanguage = form.DefaultLanguage,
                Currency = form.Currency,
                Email = form.Email,
                Sms = form.Sms,
                InApp = form.InApp,
            }, ct);
            TempData["Toast"] = "Enterprise settings saved.";
            return RedirectToAction(nameof(Settings));
        }
        catch (ApiValidationException ex)
        {
            ModelState.AddApiErrors(ex);
            return View(form);
        }
    }

    private async Task<IReadOnlyList<SelectOption>> ZoneOptionsAsync(CancellationToken ct) =>
        (await zones.AllAsync(ct)).Select(z => new SelectOption(z.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), z.Name)).ToList();

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(100, value.Trim().Length)];
}
