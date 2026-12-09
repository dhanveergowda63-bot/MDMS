using System.Globalization;
using Mdms.Contracts.Alerts;
using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Bills;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Services.Export;
using Mdms.Web.Services.Pdf;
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
    DashboardsApiClient dashboards,
    ConsumptionCharts consumption,
    BillsApiClient bills) : Controller
{
    private const int PageSize = 10;
    // Exports page through the API 100 rows at a time; these keep one download reasonable.
    private const int AuditCsvLimit = 50_000;
    private const int AuditPdfLimit = 2_000;

    [HttpGet("")]
    [HttpGet("dashboard")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        var zonesTask = ApiSnapshot.ReadAsync(() => zones.AllAsync(ct));
        var summaryTask = ApiSnapshot.ReadAsync(() => dashboards.EnterpriseAsync(ct));
        var customersTask = ApiSnapshot.ReadAsync(() => users.CountAsync(role: Roles.Customer, ct: ct));
        var billingTask = ApiSnapshot.ReadAsync(() => LatestBillSummaryAsync(ct));
        await Task.WhenAll(zonesTask, summaryTask, customersTask, billingTask);

        var (zoneRows, zoneError) = zonesTask.Result;
        var allZones = zoneRows ?? [];
        var (summary, summaryError) = summaryTask.Result;
        var (activeMeters, activeMeterError) = summary?.ActiveMeters is { } active
            ? (active, null)
            : await ApiSnapshot.ReadAsync(() => meters.CountAsync(status: "Active", ct: ct));
        var (customerCount, customerError) = customersTask.Result;
        int? criticalCount = summary?.CriticalAlerts;
        var cards = new List<StatCardViewModel>
        {
            new("Total zones", summary is null ? CountLabel(allZones.Count, zoneError) : Format.Number(summary.TotalZones),
                zoneError ?? $"{Format.Number(summary?.ActiveZones ?? allZones.Count(z => z.Status == "Active"))} active",
                "primary", "map") { RefreshKey = "zones" },
            new("Total meters", Format.Number(summary?.TotalMeters), activeMeterError ?? $"{Format.Number(activeMeters)} active",
                "neutral", "gauge") { RefreshKey = "meters" },
            new("Total customers", CountLabel(customerCount, customerError), customerError ?? "Across all zones", "neutral", "users"),
            new("Unresolved critical alerts", Format.Number(criticalCount), summaryError ?? (summary?.UnresolvedAlerts is { } unresolved
                ? $"{Format.Number(unresolved)} unresolved across all severities" : "Open or acknowledged"),
                criticalCount > 0 ? "danger" : "neutral", "alert") { Link = AlertLinks.EnterpriseCritical(), RefreshKey = "critical" },
        };
        var (bill, billError) = billingTask.Result;
        var billingCards = new List<StatCardViewModel>
        {
            new(bill is null ? "Billed" : $"Billed for {Format.Month(bill.Month)}", Format.Money(bill?.Billed),
                billError ?? (bill!.Bills == 0 ? "Not generated yet" : $"{Format.Number(bill.Bills)} bills"), "primary", "receipt"),
            new("Collected", Format.Money(bill?.Collected), bill is null ? null : $"{Format.Number(bill.Paid)} paid bills", "success", "check"),
            new("Outstanding", Format.Money(bill?.Outstanding),
                bill is null ? null : $"{Format.Number(bill.Pending)} pending · {Format.Number(bill.Overdue)} overdue",
                bill is { Overdue: > 0 } ? "danger" : bill is { Outstanding: > 0 } ? "warning" : "neutral", "clock"),
        };
        var chart = new BarChartViewModel("Average consumption per zone", "kWh per day, last 30 days",
            summary?.AverageDailyByZone.Select(z => new ChartPoint(z.ZoneName, z.AvgDailyKwh)).ToList() ?? [], Error: summaryError)
        {
            LiveKey = "enterprise"
        };
        var criticalByZone = summary?.UnresolvedCriticalByZone;
        return View(new EnterpriseDashboardViewModel(cards, billingCards, chart, summary?.RecentCriticalAlerts ?? [], allZones,
            ZoneMapViewModel.FromZones(allZones, criticalByZone, zoneError), summaryError, criticalByZone));
    }

    [HttpGet("dashboard/map-zones")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MapZones(CancellationToken ct)
    {
        var zoneTask = ApiSnapshot.ReadAsync(() => zones.AllAsync(ct));
        var summaryTask = ApiSnapshot.ReadAsync(() => dashboards.EnterpriseAsync(ct, includeConsumption: false));
        await Task.WhenAll(zoneTask, summaryTask);
        var (rows, error) = await zoneTask;
        return error is null ? Json(ZoneMapViewModel.FromZones(rows ?? [], (await summaryTask).Data?.UnresolvedCriticalByZone).Markers)
            : Problem(detail: error, statusCode: StatusCodes.Status503ServiceUnavailable);
    }

    [HttpGet("dashboard/map-statistics")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MapStatistics(int zoneId, CancellationToken ct)
    {
        if (zoneId < 1) return BadRequest();
        var (consumption, consumptionError) = await ApiSnapshot.ReadAsync(() => MapConsumptionAsync(zoneId, ct));
        return Json(new ZoneMapStatisticsViewModel(consumption, consumptionError));
    }

    private async Task<ZoneMapConsumptionViewModel> MapConsumptionAsync(int zoneId, CancellationToken ct)
    {
        var latest = await meters.LatestDayAsync(null, ct);
        if (latest is not { } day) return new(null, null);
        var readings = await zones.ConsumptionAsync(zoneId, new DateOnly(day.Year, day.Month, 1), day, ct);
        return new(day.ToString("yyyy-MM", System.Globalization.CultureInfo.InvariantCulture),
            readings.Count == 0 ? null : readings.Sum(row => row.TotalKwh));
    }

    private static string CountLabel(int count, string? error) => error is null ? Format.Number(count) : Format.Empty;

    [HttpGet("zones")]
    public async Task<IActionResult> Zones(int page = 1, string? search = null, string? status = null, string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.UserStatus));
        sort = UrlState.AllowedSort(sort, "name", "name", "location", "adminName", "totalMeters", "totalUsers", "status");
        search = Trim(search);
        var result = await zones.ListAsync(new ZoneListQuery { Search = search, Status = status, Sort = sort, Page = Math.Max(1, page), PageSize = PageSize }, ct);
        return View(new ZonesViewModel(result, search, status, sort));
    }

    [HttpGet("zones/{id:int:min(1)}")]
    public async Task<IActionResult> ZoneDetails(int id, string? tab, string? search, string? status, string? sort,
        int page = 1, CancellationToken ct = default)
    {
        bool showCustomers = tab == "users";
        page = Math.Max(1, page);
        var zoneTask = zones.GetAsync(id, ct);
        var activeTask = meters.CountAsync(id, "Active", ct);
        var openTask = alerts.ListAsync(new AlertListQuery { ZoneId = id, Status = "Open", PageSize = 1 }, ct);
        Task<PagedResult<MeterDto>>? metersTask = null;
        Task<PagedResult<UserDto>>? customersTask = null;
        if (showCustomers)
        {
            (search, _, status, sort) = UserFilters(search, Roles.Customer, status, sort);
            customersTask = users.ListAsync(new UserListQuery
            {
                ZoneId = id, Role = Roles.Customer, Status = status, Search = search, Sort = sort, Page = page, PageSize = PageSize
            }, ct);
        }
        else
        {
            (search, status, _, sort) = MeterFilters(search, status, null, sort);
            metersTask = meters.ListAsync(new MeterListQuery
            {
                ZoneId = id, Status = status, Search = search, Sort = sort, Page = page, PageSize = PageSize
            }, ct);
        }
        await Task.WhenAll(zoneTask, activeTask, openTask, (Task?)customersTask ?? (Task?)metersTask ?? Task.CompletedTask);

        var zone = await zoneTask;
        int open = (await openTask).TotalCount;
        var cards = new List<StatCardViewModel>
        {
            new("Total meters", Format.Number(zone.TotalMeters), null, "primary", "gauge"),
            new("Active meters", Format.Number(await activeTask), null, "success", "gauge"),
            new("Customers", Format.Number(zone.TotalUsers), null, "neutral", "users"),
            new("Open alerts", Format.Number(open), "Awaiting acknowledgement", open > 0 ? "warning" : "success", "bell"),
        };
        return View(new ZoneDetailsViewModel(zone, cards, metersTask?.Result, customersTask?.Result, search, status, sort));
    }

    [HttpGet("meters")]
    public async Task<IActionResult> Meters(int page = 1, string? search = null, int? zoneId = null, string? status = null,
        string? tariff = null, string? sort = null, CancellationToken ct = default)
    {
        (search, status, tariff, sort) = MeterFilters(search, status, tariff, sort);

        var zonesTask = ZoneOptionsAsync(ct);
        var listTask = meters.ListAsync(new MeterListQuery
        {
            ZoneId = zoneId, Status = status, TariffCategory = tariff, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zonesTask, listTask);
        return View(new EnterpriseMetersViewModel(listTask.Result, zonesTask.Result, search, zoneId, status, tariff, sort));
    }

    /// <summary>Every meter that matches the page's search, filters and sort.</summary>
    [HttpGet("meters/export.csv")]
    public async Task<IActionResult> MetersCsv(string? search = null, int? zoneId = null, string? status = null,
        string? tariff = null, string? sort = null, CancellationToken ct = default)
    {
        (search, status, tariff, sort) = MeterFilters(search, status, tariff, sort);
        var rows = await meters.AllAsync(zoneId, null, status, tariff, search, sort, ct);
        await auditLogs.RecordExportAsync("Csv", ExportResources.Meters, null, ct);
        return Csv(ExportTables.Meters(rows), "meters");
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users(int page = 1, string? search = null, string? role = null, string? status = null,
        int? zoneId = null, string? sort = null, int? year = null, CancellationToken ct = default)
    {
        (search, role, status, sort) = UserFilters(search, role, status, sort);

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

    /// <summary>Every user that matches the page's search, filters and sort.</summary>
    [HttpGet("users/export.csv")]
    public async Task<IActionResult> UsersCsv(string? search = null, string? role = null, string? status = null,
        int? zoneId = null, string? sort = null, CancellationToken ct = default)
    {
        (search, role, status, sort) = UserFilters(search, role, status, sort);
        var rows = await users.AllAsync(zoneId, role, status, ct, search, sort);
        await auditLogs.RecordExportAsync("Csv", ExportResources.Users, null, ct);
        return Csv(ExportTables.Users(rows), "users");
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
        string? status = null, string? sort = null, string? type = null, CancellationToken ct = default)
    {
        severity = UrlState.Allowed(severity, FilterOptions.Values(FilterOptions.Severity));
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.AlertStatus));
        type = UrlState.Allowed(type, FilterOptions.Values(FilterOptions.AlertType));
        sort = UrlState.Allowed(sort, "createdAt", "-createdAt") ?? "-createdAt";
        search = Trim(search);
        page = Math.Clamp(page, 1, 10_000);

        var zonesTask = ZoneOptionsAsync(ct);
        bool unresolved = status == AlertLinks.Unresolved;
        var listTask = ApiSnapshot.ReadAsync(() => alerts.ListAsync(new AlertListQuery
        {
            ZoneId = zoneId, Severity = severity, Status = unresolved ? null : status, Unresolved = unresolved ? true : null,
            Type = type, Search = search, Sort = sort,
            Page = page, PageSize = PageSize,
        }, ct));
        await Task.WhenAll(zonesTask, listTask);
        var (list, error) = listTask.Result;
        if (list is not null)
        {
            int lastPage = new PagerViewModel(page, PageSize, list.TotalCount).TotalPages;
            if (page > lastPage) return LocalRedirect(UrlState.With(Request, ("page", lastPage.ToString())));
        }
        return View(new EnterpriseAlertsViewModel(list ?? new([], page, PageSize, 0),
            zonesTask.Result, search, zoneId, severity, status, sort, type, error is not null));
    }

    [HttpGet("audit-logs")]
    public async Task<IActionResult> AuditLogs(int page = 1, string? search = null, string? status = null,
        DateOnly? from = null, DateOnly? to = null, string? sort = null, int? userId = null, int? zoneId = null, CancellationToken ct = default)
    {
        var filters = AuditFilters(search, status, from, to, sort, userId, zoneId, page);
        return View(new AuditLogsViewModel(await auditLogs.ListAsync(filters, ct), filters));
    }

    /// <summary>The audit log with the page's filters, as CSV.</summary>
    [HttpGet("audit-logs/export.csv")]
    public async Task<IActionResult> AuditLogsCsv(string? search = null, string? status = null,
        DateOnly? from = null, DateOnly? to = null, string? sort = null, int? userId = null, int? zoneId = null, CancellationToken ct = default)
    {
        var (rows, _) = await auditLogs.AllAsync(AuditFilters(search, status, from, to, sort, userId, zoneId), AuditCsvLimit, ct);
        await auditLogs.RecordExportAsync("Csv", ExportResources.AuditLogs, null, ct);
        return Csv(ExportTables.AuditLogs(rows), "audit-logs");
    }

    /// <summary>The audit log with the page's filters, as a PDF (the first entries in the page's order).</summary>
    [HttpGet("audit-logs/pdf")]
    public async Task<IActionResult> AuditLogsPdf(string? search = null, string? status = null,
        DateOnly? from = null, DateOnly? to = null, string? sort = null, int? userId = null, int? zoneId = null, CancellationToken ct = default)
    {
        var filters = AuditFilters(search, status, from, to, sort, userId, zoneId);
        var (rows, total) = await auditLogs.AllAsync(filters, AuditPdfLimit, ct);

        var parts = new List<string>();
        if (filters.Search is not null) parts.Add($"search \"{filters.Search}\"");
        if (filters.Status is not null) parts.Add($"status {filters.Status}");
        if (filters.UserId is int auditUser) parts.Add($"user #{auditUser}");
        if (filters.ZoneId is int auditZone) parts.Add($"zone #{auditZone}");

        var now = clock.GetUtcNow();
        await auditLogs.RecordExportAsync("Pdf", ExportResources.AuditLogs, null, ct);
        return File(PdfReports.AuditLog(rows, total, filters.From, filters.To, string.Join(" · ", parts), now),
            "application/pdf", PdfReports.FileName("audit-logs", now));
    }

    [HttpGet("billing")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Billing(string? month, CancellationToken ct)
    {
        var months = FinishedMonths(12);
        string selected = months.Any(m => m.Value == month) ? month! : months[0].Value;
        string label = months.First(m => m.Value == selected).Label;
        var (year, number) = ParseMonth(selected);

        var (s, error) = await ApiSnapshot.ReadAsync(() => bills.SummaryAsync(year, number, ct));
        var cards = new List<StatCardViewModel>
        {
            new($"Bills for {label}", s is null ? Format.Empty : Format.Number(s.Bills),
                error ?? (s!.Bills == 0 ? "Not generated yet" : $"{s.Pending} pending · {s.Overdue} overdue · {s.Paid} paid"),
                "primary", "receipt"),
            new("Billed", Format.Money(s?.Billed), "Bill amounts plus late fees", "neutral", "receipt"),
            new("Collected", Format.Money(s?.Collected), "Paid bills", "success", "check"),
            new("Outstanding", Format.Money(s?.Outstanding), "Pending and overdue bills",
                s is { Overdue: > 0 } ? "danger" : s is { Outstanding: > 0 } ? "warning" : "neutral", "clock"),
        };
        return View(new EnterpriseBillingViewModel(selected, label, months, cards, error));
    }

    [HttpPost("billing/generate")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateBills(string month, CancellationToken ct)
    {
        var months = FinishedMonths(12);
        if (months.FirstOrDefault(m => m.Value == month) is not { } chosen)
        {
            return Toast("Choose a finished month to bill.", "error", null);
        }
        var (year, number) = ParseMonth(chosen.Value);
        try
        {
            var r = await bills.GenerateAsync(year, number, ct);
            return Toast($"{chosen.Label}: {r.Created} bills created, {r.Skipped} already billed.", "success", chosen.Value);
        }
        catch (ApiException ex) when (ex is ApiValidationException or ApiConflictException)
        {
            string message = ex is ApiValidationException v ? string.Join(" ", v.Errors.Values.SelectMany(e => e)) : ex.Message;
            return Toast(message, "error", chosen.Value);
        }
    }

    [HttpPost("billing/process-due")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ProcessDueBills(string? month, CancellationToken ct)
    {
        var r = await bills.ProcessDueAsync(ct);
        return Toast($"{r.Overdue} bills marked overdue, {r.Reminded} due-date reminders sent.", "success", month);
    }

    // Post/redirect/get back to the billing page of that month, with the result as a toast.
    private RedirectToActionResult Toast(string message, string tone, string? month)
    {
        TempData["Toast"] = message;
        TempData["ToastTone"] = tone;
        return RedirectToAction(nameof(Billing), new { month });
    }

    // The last `count` finished months in India time, newest first: ("2026-11", "November 2026").
    private List<SelectOption> FinishedMonths(int count)
    {
        var today = DateOnly.FromDateTime(Format.ToIndia(clock.GetUtcNow()).DateTime);
        var first = new DateOnly(today.Year, today.Month, 1);
        return Enumerable.Range(1, count)
            .Select(i => first.AddMonths(-i))
            .Select(m => new SelectOption(m.ToString("yyyy-MM", CultureInfo.InvariantCulture), m.ToString("MMMM yyyy", CultureInfo.InvariantCulture)))
            .ToList();
    }

    // The dashboard shows the last finished month, or the month before it while the last one is not billed yet.
    private async Task<BillMonthSummaryDto> LatestBillSummaryAsync(CancellationToken ct)
    {
        var months = FinishedMonths(2).Select(m => ParseMonth(m.Value)).ToList();
        var last = await bills.SummaryAsync(months[0].Year, months[0].Month, ct);
        return last.Bills > 0 ? last : await bills.SummaryAsync(months[1].Year, months[1].Month, ct);
    }

    private static (int Year, int Month) ParseMonth(string value) =>
        (int.Parse(value[..4], CultureInfo.InvariantCulture), int.Parse(value[5..], CultureInfo.InvariantCulture));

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

    private FileContentResult Csv(CsvFile csv, string what) =>
        File(csv.ToBytes(), "text/csv; charset=utf-8", CsvFile.FileName(what, clock.GetUtcNow()));

    private static (string? Search, string? Status, string? Tariff, string Sort) MeterFilters(
        string? search, string? status, string? tariff, string? sort) =>
        (Trim(search),
         UrlState.Allowed(status, FilterOptions.Values(FilterOptions.MeterStatus)),
         UrlState.Allowed(tariff, FilterOptions.Values(FilterOptions.Tariff)),
         UrlState.AllowedSort(sort, "meterNumber", "meterNumber", "ownerName", "zoneName", "tariffCategory", "lastReadingKwh", "lastReadingAt", "status"));

    private static (string? Search, string? Role, string? Status, string Sort) UserFilters(
        string? search, string? role, string? status, string? sort) =>
        (Trim(search),
         UrlState.Allowed(role, Roles.All),
         UrlState.Allowed(status, FilterOptions.Values(FilterOptions.UserStatus)),
         UrlState.AllowedSort(sort, "name", "name", "email", "phone", "role", "zoneId", "meterCount", "createdAt", "status"));

    private static AuditLogListQuery AuditFilters(string? search, string? status, DateOnly? from, DateOnly? to, string? sort,
        int? userId, int? zoneId, int page = 1)
    {
        if (from is DateOnly f && to is DateOnly t && f > t) (from, to) = (to, from); // keep the range the right way round
        return new AuditLogListQuery
        {
            Search = Trim(search),
            Status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.AuditStatus)),
            From = from,
            To = to,
            Sort = UrlState.AllowedSort(sort, "-loggedAt", "id", "loggedAt", "userName", "actionType", "resourceType", "status"),
            UserId = userId is > 0 ? userId : null,
            ZoneId = zoneId is > 0 ? zoneId : null,
            Page = Math.Max(1, page),
            PageSize = PageSize,
        };
    }

    private async Task<IReadOnlyList<SelectOption>> ZoneOptionsAsync(CancellationToken ct) =>
        (await zones.AllAsync(ct)).Select(z => new SelectOption(z.Id.ToString(System.Globalization.CultureInfo.InvariantCulture), z.Name)).ToList();

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(100, value.Trim().Length)];
}
