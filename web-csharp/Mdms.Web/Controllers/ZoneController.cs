using Mdms.Contracts.Alerts;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Settings;
using Mdms.Contracts.Users;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Shared;
using Mdms.Web.ViewModels.Zone;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>
/// The zone admin's pages. The zone always comes from the sign-in cookie
/// (<see cref="CurrentUser.RequireZoneId"/>), never from the URL, so a zone admin
/// only ever sees their own zone.
/// </summary>
[Authorize(Policy = Policies.ZoneAdmin)]
[Route("zone")]
public sealed class ZoneController(
    ZonesApiClient zones,
    MetersApiClient meters,
    UsersApiClient users,
    AlertsApiClient alerts,
    SettingsApiClient settings,
    ConsumptionCharts consumption) : Controller
{
    private const int PageSize = 10;
    private int MyZone => User.RequireZoneId();

    [HttpGet("")]
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        int zone = MyZone;
        var zoneTask = zones.GetAsync(zone, ct);
        var activeTask = meters.CountAsync(zone, "Active", ct);
        var pendingTask = meters.CountAsync(zone, "Pending", ct);
        var offTask = meters.CountAsync(zone, "Deactivated", ct);
        var customersTask = users.CountAsync(zone, Roles.Customer, ct: ct);
        var openTask = alerts.CountAsync(zone, unresolved: true, ct: ct);
        var criticalTask = alerts.CountAsync(zone, "Critical", true, ct);
        var recentTask = alerts.ListAsync(new AlertListQuery { ZoneId = zone, Sort = "-createdAt", PageSize = 5 }, ct);
        await Task.WhenAll(zoneTask, activeTask, pendingTask, offTask, customersTask, openTask, criticalTask, recentTask);

        int totalMeters = activeTask.Result + pendingTask.Result + offTask.Result;
        var cards = new List<StatCardViewModel>
        {
            new("Meters", Format.Number(totalMeters), $"{activeTask.Result} active", "primary", "gauge"),
            new("Customers", Format.Number(customersTask.Result), "in this zone", "neutral", "users"),
            new("Open alerts", Format.Number(openTask.Result), "not resolved yet", openTask.Result > 0 ? "warning" : "success", "bell"),
            new("Critical alerts", Format.Number(criticalTask.Result), "open and critical", criticalTask.Result > 0 ? "danger" : "success", "alert"),
        };
        var donut = MeterStatusDonut(activeTask.Result, pendingTask.Result, offTask.Result);
        return View(new ZoneDashboardViewModel(zoneTask.Result, cards, donut, recentTask.Result.Items));
    }

    [HttpGet("meters")]
    public async Task<IActionResult> Meters(int page = 1, string? search = null, string? status = null,
        string? tariff = null, string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.MeterStatus));
        tariff = UrlState.Allowed(tariff, FilterOptions.Values(FilterOptions.Tariff));
        sort = UrlState.Allowed(sort, "meterNumber", "-lastReadingAt", "status") ?? "meterNumber";
        search = Trim(search);

        var zoneTask = zones.GetAsync(MyZone, ct);
        var listTask = meters.ListAsync(new MeterListQuery
        {
            ZoneId = MyZone, Status = status, TariffCategory = tariff, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zoneTask, listTask);
        return View(new ZoneMetersViewModel(zoneTask.Result.Name, listTask.Result, search, status, tariff, sort));
    }

    [HttpGet("meters/{id:int:min(1)}")]
    public async Task<IActionResult> MeterDetails(int id, string? range = null, CancellationToken ct = default)
    {
        MeterDto meter = await meters.GetAsync(id, ct);
        if (meter.ZoneId != MyZone) return NotFound(); // another zone's meter looks like a missing one

        var period = ConsumptionPeriod.Create(range, ConsumptionCharts.AnchorDay(meter.LastReadingAt));
        var ownerTask = users.GetAsync(meter.OwnerId, ct);
        var ownerMetersTask = meters.ListAsync(new MeterListQuery { OwnerId = meter.OwnerId, PageSize = 20 }, ct);
        var alertsTask = alerts.ListAsync(new AlertListQuery { ZoneId = MyZone, Search = meter.MeterNumber, Sort = "-createdAt", PageSize = 10 }, ct);
        var usageTask = consumption.MeterAsync(meter.Id, period, ct);
        await Task.WhenAll(ownerTask, ownerMetersTask, alertsTask, usageTask);

        var meterAlerts = alertsTask.Result.Items.Where(a => a.MeterId == meter.Id).ToList();
        var usage = new TimeChartViewModel("Consumption", $"Meter {meter.MeterNumber}", period, "bar",
            [new ChartSeries(meter.MeterNumber, usageTask.Result)]);
        return View(new ZoneMeterDetailsViewModel(meter, ownerTask.Result, ownerMetersTask.Result.Items, meterAlerts, usage));
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users(int page = 1, string? search = null, string? status = null,
        string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.UserStatus));
        sort = UrlState.Allowed(sort, "name", "-createdAt") ?? "name";
        search = Trim(search);

        var zoneTask = zones.GetAsync(MyZone, ct);
        var listTask = users.ListAsync(new UserListQuery
        {
            ZoneId = MyZone, Role = Roles.Customer, Status = status, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zoneTask, listTask);
        return View(new ZoneUsersViewModel(zoneTask.Result.Name, listTask.Result, search, status, sort));
    }

    [HttpGet("reports")]
    public async Task<IActionResult> Reports(string? range = null, DateOnly? from = null, DateOnly? to = null,
        [FromQuery(Name = "meters")] int[]? meterIds = null, CancellationToken ct = default)
    {
        int zone = MyZone; // always the signed-in zone admin's zone, never one from the URL
        DateOnly latest = ConsumptionCharts.AnchorDay(await meters.LatestDayAsync(zone, ct));
        var period = ConsumptionPeriod.Create(range, latest);
        var usageTask = consumption.ZoneAsync(zone, period, ct);
        var reportTask = ConsumptionReportAsync(zone, latest, from, to, meterIds ?? [], ct);
        var zoneTask = zones.GetAsync(zone, ct);
        var statusTasks = FilterOptions.MeterStatus.ToDictionary(o => o.Value, o => meters.CountAsync(zone, o.Value, ct));
        var tariffTasks = FilterOptions.Tariff.ToDictionary(o => o.Value, o => CountByTariffAsync(zone, o.Value, ct));
        var severityTasks = FilterOptions.Severity.ToDictionary(o => o.Value, o => alerts.CountAsync(zone, o.Value, ct: ct));
        var customersTask = users.CountAsync(zone, Roles.Customer, ct: ct);
        var countTasks = statusTasks.Values.Concat(tariffTasks.Values).Concat(severityTasks.Values).ToList();
        countTasks.Add(customersTask);
        await Task.WhenAll(countTasks);
        await Task.WhenAll(zoneTask, usageTask, reportTask);

        int total = statusTasks.Values.Sum(t => t.Result);
        int alertTotal = severityTasks.Values.Sum(t => t.Result);
        var cards = new List<StatCardViewModel>
        {
            new("Meters", Format.Number(total), $"{statusTasks["Active"].Result} active", "primary", "gauge"),
            new("Customers", Format.Number(customersTask.Result), null, "neutral", "users"),
            new("Alerts (all time)", Format.Number(alertTotal), $"{severityTasks["Critical"].Result} critical", "warning", "bell"),
            new("Meters per customer", customersTask.Result == 0 ? Format.Empty : Format.Number(total / (decimal)customersTask.Result, 2), null, "neutral", "chart"),
        };
        var donut = MeterStatusDonut(statusTasks["Active"].Result, statusTasks["Pending"].Result, statusTasks["Deactivated"].Result);
        var byTariff = new BarChartViewModel("Meters by tariff", "How meters in this zone are billed",
            tariffTasks.Select(t => new ChartPoint(t.Key, t.Value.Result)).ToList(), "meters");
        var bySeverity = new BarChartViewModel("Alerts by severity", "All alerts raised in this zone",
            severityTasks.Select(t => new ChartPoint(t.Key, t.Value.Result)).ToList(), "alerts");
        var usage = new TimeChartViewModel("Zone consumption", "All meters in the zone added up", period, "line",
            [new ChartSeries(zoneTask.Result.Name, usageTask.Result)]);
        return View(new ZoneReportsViewModel(zoneTask.Result.Name, cards, donut, byTariff, bySeverity, usage, reportTask.Result));
    }

    /// <summary>
    /// Consumption of the zone (GET /zones/{zone}/consumption) or of chosen meters
    /// (GET /meters/{id}/readings, one request per meter) for a period of at most one year.
    /// Without dates the report shows the 30 days up to the latest reading.
    /// </summary>
    private async Task<ZoneConsumptionReportViewModel> ConsumptionReportAsync(
        int zone, DateOnly latest, DateOnly? from, DateOnly? to, int[] meterIds, CancellationToken ct)
    {
        var zoneMeters = await meters.AllAsync(zone, null, null, null, null, "meterNumber", ct);
        DateOnly end = to ?? latest;
        DateOnly start = from ?? end.AddDays(-29);

        // Only meters of this zone can be chosen; other ids are ignored (the API checks again).
        var selected = zoneMeters.Where(m => meterIds.Contains(m.Id)).ToList();
        var selectedIds = selected.Select(m => m.Id).ToList();

        var errors = new Dictionary<string, string>();
        if (ModelState.TryGetValue("from", out var fromState) && fromState.Errors.Count > 0) errors["from"] = "Enter a valid date.";
        if (ModelState.TryGetValue("to", out var toState) && toState.Errors.Count > 0) errors["to"] = "Enter a valid date.";
        if (errors.Count == 0 && start > end) errors["to"] = "'To' must be on or after 'From'.";
        else if (errors.Count == 0 && end > start.AddYears(1)) errors["to"] = "Choose a period of at most one year.";
        if (selected.Count > ZoneConsumptionReportViewModel.MaxMeters)
            errors["meters"] = $"Choose at most {ZoneConsumptionReportViewModel.MaxMeters} meters.";
        if (errors.Count > 0)
            return new(start, end, zoneMeters, selectedIds, errors, [], null);

        var days = Enumerable.Range(0, end.DayNumber - start.DayNumber + 1).Select(start.AddDays).ToList();
        List<ChartSeries> series;
        int meterCount;
        if (selected.Count == 0)
        {
            var rows = await zones.ConsumptionAsync(zone, start, end, ct);
            var byDay = rows.ToDictionary(r => r.Date, r => r.TotalKwh);
            series = [new ChartSeries("Whole zone", days.Select(d => byDay.GetValueOrDefault(d)).ToList())];
            meterCount = zoneMeters.Count;
        }
        else
        {
            var readings = await Task.WhenAll(selected.Select(m => meters.ReadingsAsync(m.Id, start, end, ct)));
            series = selected.Select((m, i) =>
            {
                var byDay = readings[i].ToDictionary(r => r.Date, r => r.ConsumptionKwh);
                return new ChartSeries(m.MeterNumber, days.Select(d => byDay.GetValueOrDefault(d)).ToList());
            }).ToList();
            meterCount = selected.Count;
        }

        decimal[] daily = days.Select((_, i) => series.Sum(s => s.Values[i])).ToArray();
        decimal total = daily.Sum();
        int peak = Array.IndexOf(daily, daily.Max());
        string scope = selected.Count == 0 ? "Whole zone" : selected.Count == 1 ? $"Meter {selected[0].MeterNumber}" : $"{selected.Count} meters";
        string periodText = $"{Format.Date(start)} – {Format.Date(end)}";

        var reportCards = new List<StatCardViewModel>
        {
            new("Total consumption", Format.Kwh(total), $"{days.Count} days · {scope}", "primary", "zap"),
            new("Daily average", Format.Kwh(total / days.Count, 2), "per day in the period", "neutral", "chart"),
            new("Average per meter", meterCount == 0 ? Format.Empty : Format.Kwh(total / meterCount / days.Count, 2),
                $"per day · {meterCount} meter(s)", "neutral", "gauge"),
            new("Peak day", total == 0 ? Format.Empty : Format.Kwh(daily[peak], 2), total == 0 ? null : Format.Date(days[peak]), "warning", "alert"),
        };
        var labels = days.Select(d => d.ToString("dd MMM", System.Globalization.CultureInfo.InvariantCulture)).ToList();
        var chart = new TrendChartViewModel("Consumption trend", $"{scope} · {periodText}", "line", labels, series);
        return new(start, end, zoneMeters, selectedIds, errors, reportCards, chart);
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(int page = 1, string? search = null, string? severity = null,
        string? status = null, string? sort = null, CancellationToken ct = default)
    {
        severity = UrlState.Allowed(severity, FilterOptions.Values(FilterOptions.Severity));
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.AlertStatus));
        sort = UrlState.Allowed(sort, "createdAt", "-createdAt") ?? "-createdAt";
        search = Trim(search);

        var zoneTask = zones.GetAsync(MyZone, ct);
        var listTask = alerts.ListAsync(new AlertListQuery
        {
            ZoneId = MyZone, Severity = severity, Status = status, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zoneTask, listTask);
        return View(new ZoneAlertsViewModel(zoneTask.Result.Name, listTask.Result, search, severity, status, sort));
    }

    [HttpGet("settings")]
    public async Task<IActionResult> Settings(CancellationToken ct)
    {
        var zoneTask = zones.GetAsync(MyZone, ct);
        var settingsTask = settings.ZoneAsync(MyZone, ct);
        await Task.WhenAll(zoneTask, settingsTask);
        var s = settingsTask.Result;
        var form = new ZoneSettingsForm
        {
            HighConsumptionKwh = s.Thresholds.HighConsumptionKwh,
            LowConsumptionKwh = s.Thresholds.LowConsumptionKwh,
            AbnormalReadingsPerDay = s.Thresholds.AbnormalReadingsPerDay,
            InactiveMeterHours = s.Thresholds.InactiveMeterHours,
            Email = s.Channels.Email,
            Sms = s.Channels.Sms,
            InApp = s.Channels.InApp,
        };
        return View(new ZoneSettingsViewModel(zoneTask.Result.Name, form));
    }

    [HttpPost("settings")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Settings([Bind(Prefix = "Form")] ZoneSettingsForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                // Always the signed-in admin's own zone, never one from the form.
                await settings.SaveZoneAsync(MyZone, new UpdateZoneSettingsRequest
                {
                    HighConsumptionKwh = form.HighConsumptionKwh!.Value,
                    LowConsumptionKwh = form.LowConsumptionKwh!.Value,
                    AbnormalReadingsPerDay = form.AbnormalReadingsPerDay!.Value,
                    InactiveMeterHours = form.InactiveMeterHours!.Value,
                    Email = form.Email,
                    Sms = form.Sms,
                    InApp = form.InApp,
                }, ct);
                TempData["Toast"] = "Zone settings saved.";
                return RedirectToAction(nameof(Settings));
            }
            catch (ApiValidationException ex)
            {
                ModelState.AddApiErrors(ex, "Form");
            }
        }
        var zone = await zones.GetAsync(MyZone, ct);
        return View(new ZoneSettingsViewModel(zone.Name, form));
    }

    private async Task<int> CountByTariffAsync(int zone, string tariff, CancellationToken ct) =>
        (await meters.ListAsync(new MeterListQuery { ZoneId = zone, TariffCategory = tariff, PageSize = 1 }, ct)).TotalCount;

    private static DonutViewModel MeterStatusDonut(int active, int pending, int deactivated) =>
        new("Meters by status", "Active, pending and deactivated",
            [new("Active", active, "success"), new("Pending", pending, "warning"), new("Deactivated", deactivated, "danger")]);

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(100, value.Trim().Length)];
}
