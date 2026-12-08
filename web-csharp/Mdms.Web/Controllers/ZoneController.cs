using Mdms.Contracts.Alerts;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Settings;
using Mdms.Contracts.Users;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Services.Export;
using Mdms.Web.Services.Pdf;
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
    ImportsApiClient imports,
    TimeProvider clock,
    DashboardsApiClient dashboards,
    ConsumptionCharts consumption) : Controller
{
    private const long MaxImportBytes = 1_048_576; // the API's limit
    private const int PageSize = 10;
    private int MyZone => User.RequireZoneId();

    [HttpGet("")]
    [HttpGet("dashboard")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Dashboard(string? range, CancellationToken ct)
    {
        int zone = MyZone;
        var zoneTask = ApiSnapshot.ReadAsync(() => zones.GetAsync(zone, ct));
        var summaryTask = ApiSnapshot.ReadAsync(() => dashboards.ZoneAsync(zone, ct));
        var meterTask = ApiSnapshot.ReadAsync(() => meters.AllAsync(zone, null, null, null, null, "id", ct));
        await Task.WhenAll(zoneTask, summaryTask, meterTask);
        var (summary, summaryError) = await summaryTask;
        var (zoneDetails, _) = await zoneTask;
        var (mapMeters, mapError) = await meterTask;
        var usage = summary?.ChangePercent;
        var comparison = summary?.ThisMonthAvgKwhPerMeter is { } current && summary.BaselineAvgKwhPerMeter is { } baseline
            ? $"{Format.Number(current)} kWh per meter/day this month vs {Format.Number(baseline)} before" : null;
        var cards = new List<StatCardViewModel>
        {
            new("Active meters", summary is null ? Format.Empty : Format.Number(summary.ActiveMeters),
                summary is null ? summaryError : $"of {Format.Number(summary.TotalMeters)} meters in the zone",
                "success", "gauge") { RefreshKey = "active" },
            new("Average usage", usage is null ? Format.Empty : $"{Format.Number(usage)}%", comparison,
                usage > 10 ? "warning" : "energy", "chart") { RefreshKey = "usage" },
            new("Pending alerts", summary is null ? Format.Empty : Format.Number(summary.PendingAlerts),
                "Open or acknowledged", summary?.PendingAlerts > 0 ? "warning" : "neutral", "bell") { RefreshKey = "pending" },
            new("Unresolved critical alerts", Format.Number(summary?.CriticalAlerts),
                summary?.MetersWithCriticalAlerts is { } affected
                    ? $"{Format.Number(affected)} affected {(affected == 1 ? "meter" : "meters")}" : summaryError,
                summary?.CriticalAlerts > 0 ? "danger" : "neutral", "alert") { Link = AlertLinks.ZoneCritical(), RefreshKey = "critical" },
        };
        bool month = range == ConsumptionPeriod.Month;
        var history = summary?.History.OrderBy(d => d.Date).ToList() ?? [];
        List<ChartPoint> points = [];
        if (history.Count > 0)
        {
            var latest = history[^1].Date;
            points = month
                ? history.Where(d => d.Date.Year == latest.Year && d.Date.Month == latest.Month)
                    .GroupBy(d => (d.Date.Day - 1) / 7 + 1).Select(g => new ChartPoint($"Week {g.Key}", g.Sum(d => d.TotalKwh))).ToList()
                : history.TakeLast(7).Select(d => new ChartPoint(Format.Date(d.Date), d.TotalKwh)).ToList();
        }
        var chart = new TrendChartViewModel("Zone consumption", month ? "Total kWh per week, this month" : "Total kWh per day, last 7 days",
            month ? "bar" : "line", points.Select(p => p.Label).ToList(), [new ChartSeries("Consumption", points.Select(p => p.Value).ToList())]);
        var map = mapMeters is null ? null : MeterMapViewModel.Create(zone, mapMeters, summary?.MeterAlerts);
        return View(new ZoneDashboardViewModel(zoneDetails, summary?.ZoneName, cards, chart, month, summaryError, map, mapError));
    }

    [HttpGet("dashboard/map-meters")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> MapMeters(CancellationToken ct)
    {
        int zone = MyZone;
        var meterTask = ApiSnapshot.ReadAsync(() => meters.AllAsync(zone, null, null, null, null, "id", ct));
        var alertTask = ApiSnapshot.ReadAsync(() => dashboards.ZoneMeterAlertsAsync(zone, ct));
        await Task.WhenAll(meterTask, alertTask);
        var (rows, error) = await meterTask;
        return rows is null ? Problem(detail: error, statusCode: StatusCodes.Status503ServiceUnavailable)
            : Json(MeterMapViewModel.Create(zone, rows, (await alertTask).Data));
    }

    [HttpGet("meters")]
    public async Task<IActionResult> Meters(int page = 1, string? search = null, string? status = null,
        string? tariff = null, string? sort = null, CancellationToken ct = default)
    {
        (search, status, tariff, sort) = MeterFilters(search, status, tariff, sort);

        var zoneTask = zones.GetAsync(MyZone, ct);
        var listTask = meters.ListAsync(new MeterListQuery
        {
            ZoneId = MyZone, Status = status, TariffCategory = tariff, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zoneTask, listTask);
        return View(new ZoneMetersViewModel(zoneTask.Result.Name, listTask.Result, search, status, tariff, sort));
    }

    /// <summary>Every meter of the zone that matches the page's search, filters and sort.</summary>
    [HttpGet("meters/export.csv")]
    public async Task<IActionResult> MetersCsv(string? search = null, string? status = null, string? tariff = null,
        string? sort = null, CancellationToken ct = default)
    {
        (search, status, tariff, sort) = MeterFilters(search, status, tariff, sort);
        var rows = await meters.AllAsync(MyZone, null, status, tariff, search, sort, ct);
        return Csv(ExportTables.Meters(rows), "meters");
    }

    [HttpGet("users")]
    public async Task<IActionResult> Users(int page = 1, string? search = null, string? status = null,
        string? sort = null, CancellationToken ct = default)
    {
        (search, status, sort) = UserFilters(search, status, sort);

        var zoneTask = zones.GetAsync(MyZone, ct);
        var listTask = users.ListAsync(new UserListQuery
        {
            ZoneId = MyZone, Role = Roles.Customer, Status = status, Search = search, Sort = sort,
            Page = Math.Max(1, page), PageSize = PageSize,
        }, ct);
        await Task.WhenAll(zoneTask, listTask);
        return View(new ZoneUsersViewModel(zoneTask.Result.Name, listTask.Result, search, status, sort));
    }

    /// <summary>Every customer of the zone that matches the page's search, filter and sort.</summary>
    [HttpGet("users/export.csv")]
    public async Task<IActionResult> UsersCsv(string? search = null, string? status = null, string? sort = null, CancellationToken ct = default)
    {
        (search, status, sort) = UserFilters(search, status, sort);
        var rows = await users.AllAsync(MyZone, Roles.Customer, status, ct, search, sort);
        return Csv(ExportTables.Users(rows), "customers");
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
        DateOnly start = from ?? end.AddDays(-Math.Min(29, end.DayNumber));

        // Resolve the selection against the signed-in zone's meters before reading or exporting.
        var selected = zoneMeters.Where(m => meterIds.Contains(m.Id)).ToList();
        var selectedIds = selected.Select(m => m.Id).ToList();

        var errors = new Dictionary<string, string>();
        if (ModelState.TryGetValue("from", out var fromState) && fromState.Errors.Count > 0) errors["from"] = "Enter a valid date.";
        if (ModelState.TryGetValue("to", out var toState) && toState.Errors.Count > 0) errors["to"] = "Enter a valid date.";
        if (errors.Count == 0 && start > end) errors["to"] = "'To' must be on or after 'From'.";
        else if (errors.Count == 0 && end.DayNumber - start.DayNumber >= 366) errors["to"] = "Choose a period of at most 366 days.";
        if (meterIds.Except(selectedIds).Any()) errors["meters"] = "Choose meters from your zone.";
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

    [HttpGet("reports/{format:regex(^(pdf|csv)$)}")]
    public async Task<IActionResult> DownloadReport(string format, DateOnly? from, DateOnly? to,
        [FromQuery(Name = "meters")] int[]? meterIds, CancellationToken ct)
    {
        int zoneId = MyZone;
        var latest = to ?? ConsumptionCharts.AnchorDay(await meters.LatestDayAsync(zoneId, ct));
        var report = await ConsumptionReportAsync(zoneId, latest, from, to, meterIds ?? [], ct);
        if (report.Chart is not { } chart)
            return BadRequest(string.Join(" ", report.Errors.Values));

        string name = $"zone-{zoneId}-consumption-{report.From:yyyy-MM-dd}-to-{report.To:yyyy-MM-dd}";
        var now = clock.GetUtcNow();
        if (format == "csv")
        {
            var csv = new CsvFile("Date", "Meter", "Consumption (kWh)");
            foreach (var series in chart.Series)
                for (int i = 0; i < series.Values.Count; i++)
                    csv.Row(report.From.AddDays(i), series.Label, series.Values[i]);
            return Csv(csv, name);
        }

        var zone = await zones.GetAsync(zoneId, ct);
        byte[] pdf = report.SelectedMeterIds.Count == 0
            ? PdfReports.ZoneConsumption(zone, report.From, report.To, await zones.ConsumptionAsync(zoneId, report.From, report.To, ct), now)
            : PdfReports.SelectedMeterConsumption(zone, report.From, report.To, chart.Series, now);
        return File(pdf, "application/pdf", PdfReports.FileName(name, now));
    }


    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(int page = 1, string? search = null, string? severity = null,
        string? status = null, string? sort = null, string? type = null, int? meterId = null, CancellationToken ct = default)
    {
        severity = UrlState.Allowed(severity, FilterOptions.Values(FilterOptions.Severity));
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.AlertStatus));
        type = UrlState.Allowed(type, FilterOptions.Values(FilterOptions.AlertType));
        sort = UrlState.Allowed(sort, "createdAt", "-createdAt") ?? "-createdAt";
        search = Trim(search);
        page = Math.Clamp(page, 1, 10_000);

        var zoneTask = zones.GetAsync(MyZone, ct);
        bool unresolved = status == AlertLinks.Unresolved;
        int? scopedMeter = meterId is > 0 ? meterId : null;
        var listTask = ApiSnapshot.ReadAsync(() => alerts.ListAsync(new AlertListQuery
        {
            ZoneId = MyZone, MeterId = scopedMeter, Severity = severity, Status = unresolved ? null : status,
            Unresolved = unresolved ? true : null, Type = type, Search = search, Sort = sort,
            Page = page, PageSize = PageSize,
        }, ct));
        await Task.WhenAll(zoneTask, listTask);
        var (list, error) = listTask.Result;
        if (list is not null)
        {
            int lastPage = new PagerViewModel(page, PageSize, list.TotalCount).TotalPages;
            if (page > lastPage) return LocalRedirect(UrlState.With(Request, ("page", lastPage.ToString())));
        }
        return View(new ZoneAlertsViewModel(zoneTask.Result.Name, list ?? new([], page, PageSize, 0),
            search, severity, status, sort, type, error is not null, scopedMeter));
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

    // ---- CSV import (own zone only: the API takes the zone from the token) ----

    [HttpGet("import")]
    public async Task<IActionResult> Import(string? kind = null, CancellationToken ct = default) =>
        View(new ImportViewModel(ImportKind(kind), await ZoneNameAsync(ct)));

    [HttpGet("import/template/{kind}.csv")]
    public IActionResult ImportTemplate(string kind)
    {
        // Written as is (not through CsvFile): the example phone starts with +.
        string text = ImportKind(kind) == "meters"
            ? "meterNumber,ownerEmail,address,tariffCategory,installedDate,latitude,longitude\r\n" +
              "M-2001,customer@example.com,12 Beach Road Mangalore,Domestic,2026-11-01,12.914100,74.856000\r\n"
            : "name,email,phone\r\nAsha Rao,asha.rao@example.com,+91 9876543210\r\n";
        byte[] bytes = [.. System.Text.Encoding.UTF8.GetPreamble(), .. System.Text.Encoding.UTF8.GetBytes(text)];
        return File(bytes, "text/csv; charset=utf-8", $"MDMS-{ImportKind(kind)}-template.csv");
    }

    [HttpPost("import/preview")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(MaxImportBytes + 64 * 1024)]
    public async Task<IActionResult> ImportPreview(string? kind, IFormFile? file, CancellationToken ct)
    {
        kind = ImportKind(kind);
        string zoneName = await ZoneNameAsync(ct);
        string? problem = file switch
        {
            null or { Length: 0 } => "Choose a CSV file to upload.",
            { Length: > MaxImportBytes } => "The file is larger than 1 MB. Split it into smaller files.",
            _ when !file.FileName.EndsWith(".csv", StringComparison.OrdinalIgnoreCase) => "Upload a .csv file.",
            _ => null,
        };
        if (problem is not null) return View("Import", new ImportViewModel(kind, zoneName, Error: problem));

        byte[] bytes;
        using (var buffer = new MemoryStream())
        {
            await file!.CopyToAsync(buffer, ct);
            bytes = buffer.ToArray();
        }
        string fileName = Path.GetFileName(file.FileName);
        try
        {
            var preview = await imports.PreviewAsync(kind, fileName, bytes, ct);
            return View("Import", new ImportViewModel(kind, zoneName, preview, Convert.ToBase64String(bytes), fileName));
        }
        catch (ApiValidationException ex)
        {
            return View("Import", new ImportViewModel(kind, zoneName, Error: ex.Errors.Values.SelectMany(v => v).FirstOrDefault() ?? ex.Message));
        }
    }

    /// <summary>Saves every row or none. The API checks the file again, so a changed file cannot slip through.</summary>
    [HttpPost("import/commit")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(2 * MaxImportBytes)]
    public async Task<IActionResult> ImportCommit(string? kind, string? content, string? fileName, CancellationToken ct)
    {
        kind = ImportKind(kind);
        string zoneName = await ZoneNameAsync(ct);
        if (Decode(content) is not { } bytes)
            return View("Import", new ImportViewModel(kind, zoneName, Error: "The uploaded file was lost. Upload it again."));

        string name = string.IsNullOrWhiteSpace(fileName) ? $"{kind}.csv" : Path.GetFileName(fileName);
        try
        {
            var response = await imports.CommitAsync(kind, name, bytes, ct);
            if (response.Result is { } result)
            {
                TempData["Toast"] = $"Imported {result.Created} {kind}.";
                return View("Import", new ImportViewModel(kind, zoneName, Result: result, FileName: name));
            }
            return View("Import", new ImportViewModel(kind, zoneName, response.Rejected, content, name,
                Error: "Nothing was imported: some rows have errors (the data may have changed since the preview)."));
        }
        catch (ApiConflictException ex)
        {
            return View("Import", new ImportViewModel(kind, zoneName, Error: ex.Message));
        }
    }

    /// <summary>The preview's errors as a CSV: line, column, value, message.</summary>
    [HttpPost("import/errors.csv")]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(2 * MaxImportBytes)]
    public async Task<IActionResult> ImportErrors(string? kind, string? content, string? fileName, CancellationToken ct)
    {
        kind = ImportKind(kind);
        if (Decode(content) is not { } bytes) return RedirectToAction(nameof(Import), new { kind });

        var preview = await imports.PreviewAsync(kind, string.IsNullOrWhiteSpace(fileName) ? $"{kind}.csv" : Path.GetFileName(fileName), bytes, ct);
        var csv = new CsvFile("Line", "Column", "Value", "Error");
        foreach (string error in preview.FileErrors) csv.Row(null, null, null, error);
        foreach (var row in preview.Rows)
        {
            foreach (var e in row.Errors)
                csv.Row(row.Line, e.Column, e.Column is null ? null : row.Values.GetValueOrDefault(e.Column), e.Message);
        }
        return Csv(csv, $"{kind}-import-errors");
    }

    private static string ImportKind(string? kind) => kind == "meters" ? "meters" : "customers";

    private static byte[]? Decode(string? base64)
    {
        if (string.IsNullOrEmpty(base64)) return null;
        try { return Convert.FromBase64String(base64); }
        catch (FormatException) { return null; }
    }

    private async Task<string> ZoneNameAsync(CancellationToken ct) => (await zones.GetAsync(MyZone, ct)).Name;

    // ---- shared helpers ----

    private FileContentResult Csv(CsvFile csv, string what) =>
        File(csv.ToBytes(), "text/csv; charset=utf-8", CsvFile.FileName(what, clock.GetUtcNow()));

    private static (string? Search, string? Status, string? Tariff, string Sort) MeterFilters(
        string? search, string? status, string? tariff, string? sort) =>
        (Trim(search),
         UrlState.Allowed(status, FilterOptions.Values(FilterOptions.MeterStatus)),
         UrlState.Allowed(tariff, FilterOptions.Values(FilterOptions.Tariff)),
         UrlState.AllowedSort(sort, "meterNumber", "meterNumber", "ownerName", "tariffCategory", "lastReadingKwh", "lastReadingAt", "status"));

    private static (string? Search, string? Status, string Sort) UserFilters(string? search, string? status, string? sort) =>
        (Trim(search),
         UrlState.Allowed(status, FilterOptions.Values(FilterOptions.UserStatus)),
         UrlState.AllowedSort(sort, "name", "name", "email", "phone", "meterCount", "createdAt", "status"));

    private async Task<int> CountByTariffAsync(int zone, string tariff, CancellationToken ct) =>
        (await meters.ListAsync(new MeterListQuery { ZoneId = zone, TariffCategory = tariff, PageSize = 1 }, ct)).TotalCount;

    private static DonutViewModel MeterStatusDonut(int active, int pending, int deactivated) =>
        new("Meters by status", "Active, pending and deactivated",
            [new("Active", active, "success"), new("Pending", pending, "warning"), new("Deactivated", deactivated, "danger")]);

    private static string? Trim(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim()[..Math.Min(100, value.Trim().Length)];
}
