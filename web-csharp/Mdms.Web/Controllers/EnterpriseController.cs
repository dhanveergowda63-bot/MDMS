using Mdms.Contracts.Alerts;
using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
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
    TimeProvider clock) : Controller
{
    private const int PageSize = 10;

    [HttpGet("")]
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var zonesTask = zones.AllAsync(ct);
        var metersTask = meters.CountAsync(ct: ct);
        var activeMetersTask = meters.CountAsync(status: "Active", ct: ct);
        var criticalTask = alerts.CountAsync(severity: "Critical", unresolved: true, ct: ct);
        var customersTask = users.CountAsync(role: Roles.Customer, ct: ct);
        var recentTask = alerts.ListAsync(new AlertListQuery { Severity = "Critical", Sort = "-createdAt", PageSize = 5 }, ct);
        await Task.WhenAll(zonesTask, metersTask, activeMetersTask, criticalTask, customersTask, recentTask);

        var allZones = zonesTask.Result;
        var cards = new List<StatCardViewModel>
        {
            new("Zones", Format.Number(allZones.Count), $"{allZones.Count(z => z.Status == "Active")} active", "primary", "map"),
            new("Meters", Format.Number(metersTask.Result), $"{activeMetersTask.Result} active", "neutral", "gauge"),
            new("Customers", Format.Number(customersTask.Result), "across all zones", "neutral", "users"),
            new("Critical alerts", Format.Number(criticalTask.Result), "open and critical", criticalTask.Result > 0 ? "danger" : "success", "alert"),
        };
        var chart = new BarChartViewModel("Meters per zone", "Total meters in each zone",
            allZones.Select(z => new ChartPoint(z.Name, z.TotalMeters)).ToList(), "meters");
        return View(new EnterpriseDashboardViewModel(cards, chart, recentTask.Result.Items, allZones));
    }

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
    public async Task<IActionResult> Reports(CancellationToken ct)
    {
        var allZones = await zones.AllAsync(ct);
        var rowTasks = allZones.Select(async z => new ZoneComparisonRow(
            z,
            await alerts.CountAsync(z.Id, unresolved: true, ct: ct),
            await alerts.CountAsync(z.Id, "Critical", true, ct))).ToList();
        var rows = await Task.WhenAll(rowTasks);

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
        return View(new EnterpriseReportsViewModel(cards, meterChart, alertChart, rows));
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
