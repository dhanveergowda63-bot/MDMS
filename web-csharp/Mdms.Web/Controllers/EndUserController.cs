using System.Globalization;
using Mdms.Contracts.Alerts;
using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Bills;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Payments;
using Mdms.Contracts.Notifications;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Services.Pdf;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.EndUser;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// 
/// The customer's pages. Every request uses the signed-in customer's id from the
/// cookie, never an id from the URL, so a customer only ever sees their own data.
/// 
[Authorize(Policy = Policies.Customer)]
[Route("user")]
public sealed class EndUserController(
    UsersApiClient users,
    MetersApiClient meters,
    BillsApiClient bills,
    PaymentsApiClient payments,
    NotificationsApiClient notifications,
    AlertsApiClient alerts,
    TimeProvider clock,
    ConsumptionCharts consumption,
    AuditLogsApiClient auditLogs) : Controller
{
    private const int PageSize = 10;

    [HttpGet("")]
    [HttpGet("dashboard")]
    public async Task<IActionResult> Dashboard(CancellationToken ct)
    {
        int me = User.Id();

        // Independent requests run at the same time.
        var customerTask = users.GetAsync(me, ct);
        var metersTask = meters.ListAsync(new MeterListQuery { OwnerId = me, PageSize = 10 }, ct);
        var recentTask = bills.ListAsync(new BillListQuery { CustomerId = me, Sort = "-month", PageSize = 12 }, ct);
        var overdueTask = bills.ListAsync(new BillListQuery { CustomerId = me, Status = "Overdue", PageSize = 100 }, ct);
        var pendingTask = bills.ListAsync(new BillListQuery { CustomerId = me, Status = "Pending", PageSize = 100 }, ct);
        var lastPaidTask = bills.ListAsync(new BillListQuery { CustomerId = me, Status = "Paid", Sort = "-paidOn", PageSize = 1 }, ct);
        var unreadTask = notifications.UnreadCountAsync(me, ct);
        await Task.WhenAll(customerTask, metersTask, recentTask, overdueTask, pendingTask, lastPaidTask, unreadTask);

        var recent = recentTask.Result.Items;
        var latest = recent.FirstOrDefault();
        var overdue = overdueTask.Result.Items;
        decimal outstanding = overdue.Sum(b => b.AmountDue) + pendingTask.Result.Items.Sum(b => b.AmountDue);
        var lastPaid = lastPaidTask.Result.Items.FirstOrDefault();

        var cards = new List<StatCardViewModel>
        {
            new("Latest month's usage", Format.Kwh(latest?.UnitsKwh), latest is null ? null : Format.Month(latest.Month), "primary", "zap"),
            new("Latest bill", Format.Money(latest?.Amount), latest is null ? null : $"Due {Format.Date(latest.DueDate)}", "neutral", "receipt"),
            new("Outstanding", Format.Money(outstanding), overdue.Count > 0 ? $"{overdue.Count} overdue" : "Nothing overdue", overdue.Count > 0 ? "danger" : "success", "alert"),
            new("Last payment", Format.Money(lastPaid?.Amount), lastPaid is null ? "No payments yet" : $"Paid {Format.Date(lastPaid.PaidOn)}", "neutral", "receipt"),
        };

        // Year view: one bar per month, oldest first.
        var chart = new BarChartViewModel(
            "Monthly consumption",
            $"Last {recent.Count} months · {unreadTask.Result} unread notifications",
            recent.Reverse().Select(b => new ChartPoint(b.Month.ToString("MMM", System.Globalization.CultureInfo.InvariantCulture), b.UnitsKwh)).ToList());

        return View(new DashboardViewModel(customerTask.Result, metersTask.Result.Items, cards, chart, recent.Take(5).ToList()));
    }

    [HttpGet("bills")]
    public async Task<IActionResult> Bills(int page = 1, string? status = null, string? sort = null, CancellationToken ct = default)
    {
        status = UrlState.Allowed(status, FilterOptions.Values(FilterOptions.BillStatus));
        sort = UrlState.Allowed(sort, "month", "-month", "-paidOn") ?? "-month";
        var result = await bills.ListAsync(
            new BillListQuery { CustomerId = User.Id(), Status = status, Sort = sort, Page = Math.Max(1, page), PageSize = PageSize }, ct);
        return View(new BillsViewModel(result, status, sort));
    }

    [HttpGet("bills/{id:int:min(1)}")]
    public async Task<IActionResult> BillDetails(int id, CancellationToken ct)
    {
        BillDetailsDto details = await bills.GetAsync(id, ct);
        // Someone else's bill looks exactly like a missing one.
        if (details.Bill.CustomerId != User.Id()) return NotFound();

        var b = details.Bill;
        var cards = new List<StatCardViewModel>
        {
            new("Billing month", Format.Month(b.Month), $"Generated {Format.Date(b.GeneratedOn)}", "neutral", "receipt"),
            new("Total amount", Format.Money(b.Amount, 2), $"{Format.Kwh(b.UnitsKwh)} used", "primary", "zap"),
            new("Due date", Format.Date(b.DueDate), b.PaidOn is null ? null : $"Paid on {Format.Date(b.PaidOn)}", "neutral", "alert"),
            new("Status", b.Status, null, Status.Tone(b.Status), "shield"),
        };
        return View(new BillDetailsViewModel(details, cards));
    }

    /// 
    /// The bill as a PDF. Same rule as the page: the API only returns the caller's own bills, and a bill
    /// of another customer is answered with 404 here as well.
    /// 
    [HttpGet("bills/{id:int:min(1)}/pdf")]
    public async Task<IActionResult> BillPdf(int id, CancellationToken ct)
    {
        BillDetailsDto details = await bills.GetAsync(id, ct);
        if (details.Bill.CustomerId != User.Id()) return NotFound();

        await auditLogs.RecordExportAsync("Pdf", ExportResources.Bill, id.ToString(CultureInfo.InvariantCulture), ct);
        return File(PdfReports.Bill(details, clock.GetUtcNow()), "application/pdf",
            $"MDMS-bill-{details.Bill.Id}-{details.Bill.Month:yyyy-MM}.pdf");
    }


    /// The Pay page for one of the customer's unpaid bills.
    [HttpGet("bills/{id:int:min(1)}/pay")]
    public async Task<IActionResult> PayBill(int id, CancellationToken ct)
    {
        BillDetailsDto details = await bills.GetAsync(id, ct);
        if (details.Bill.CustomerId != User.Id()) return NotFound();
        if (details.Bill.Status == "Paid")
        {
            TempData["Toast"] = "This bill is already paid.";
            return Redirect($"/user/bills/{id}");
        }
        // A new key each time the page opens: the same form sent twice pays only once.
        return View(new PayBillViewModel(details.Bill, Guid.NewGuid().ToString("N")));
    }

    /// Sends the payment to the API (mock gateway), then shows the result.
    [HttpPost("bills/{id:int:min(1)}/pay")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> PayBill(int id, string method, string idempotencyKey, CancellationToken ct)
    {
        try
        {
            PaymentDto payment = await payments.PayAsync(id, method, idempotencyKey, ct);
            return Redirect($"/user/payments/{payment.Id}");
        }
        catch (ApiException ex) when (ex is ApiValidationException or ApiConflictException)
        {
            TempData["Toast"] = ex is ApiValidationException v
                ? string.Join(" ", v.Errors.Values.SelectMany(e => e))
                : ex.Message;
            TempData["ToastTone"] = "error";
            return Redirect($"/user/bills/{id}");
        }
    }

    /// Every payment attempt of the customer (success and failed).
    [HttpGet("payments")]
    public async Task<IActionResult> Payments(CancellationToken ct) =>
        View(new PaymentsViewModel(await payments.ListMineAsync(ct)));

    /// The result of one payment. Only the customer's own payments are found.
    [HttpGet("payments/{id:int:min(1)}")]
    public async Task<IActionResult> PaymentResult(int id, CancellationToken ct)
    {
        var mine = await payments.ListMineAsync(ct);
        PaymentDto? payment = mine.FirstOrDefault(p => p.Id == id);
        return payment is null ? NotFound() : View(payment);
    }

    /// 
    /// The consumption chart of one meter (?meter=, ?range=day|week|month|year) and the
    /// daily readings of one bill month (?bill=), taken from that month's bill rows.
    /// 
    [HttpGet("meter-data")]
    public async Task<IActionResult> MeterData(int? bill = null, int? meter = null, string? range = null,
        CancellationToken ct = default, DateOnly? date = null)
    {
        if (date is { Year: < 2 or > 9998 }) return BadRequest();
        int me = User.Id();
        var monthsTask = bills.ListAsync(new BillListQuery { CustomerId = me, Sort = "-month", PageSize = 12 }, ct);
        var metersTask = meters.ListAsync(new MeterListQuery { OwnerId = me, PageSize = 20 }, ct);
        await Task.WhenAll(monthsTask, metersTask);
        var months = monthsTask.Result.Items;
        var myMeters = metersTask.Result.Items;

        // Only the customer's own meters can be chosen (the API checks this again).
        MeterDto? chartMeter = myMeters.FirstOrDefault(m => m.Id == meter);
        if (chartMeter is null && meter is > 0)
        {
            // An alert can link to a meter beyond the first page of the selector.
            try
            {
                var requested = await meters.GetAsync(meter.Value, ct);
                if (requested.OwnerId == me)
                {
                    chartMeter = requested;
                    myMeters = [requested, .. myMeters];
                }
            }
            catch (ApiNotFoundException) { /* Keep the default selection for inaccessible meters. */ }
        }
        chartMeter ??= myMeters.FirstOrDefault();
        var usage = chartMeter is null ? null : await consumption.MeterAsync(chartMeter, range, date, ct);

        int? selectedId = bill is int wanted && months.Any(m => m.Id == wanted) ? wanted : months.FirstOrDefault()?.Id;
        if (selectedId is null)
            return View(new MeterDataViewModel(months, myMeters, chartMeter?.Id, usage, null, []));

        BillDetailsDto details = await bills.GetAsync(selectedId.Value, ct);
        var days = details.Days;
        decimal total = days.Sum(d => d.ConsumptionKwh);
        var peak = days.OrderByDescending(d => d.ConsumptionKwh).FirstOrDefault();
        var lowest = days.OrderBy(d => d.ConsumptionKwh).FirstOrDefault();

        var cards = new List<StatCardViewModel>
        {
            new("Total", Format.Kwh(total), $"{days.Count} days", "primary", "zap"),
            new("Daily average", Format.Kwh(days.Count == 0 ? null : total / days.Count, 2), null, "neutral", "chart"),
            new("Peak day", Format.Kwh(peak?.ConsumptionKwh, 2), peak is null ? null : Format.Date(peak.Day), "warning", "alert"),
            new("Lowest day", Format.Kwh(lowest?.ConsumptionKwh, 2), lowest is null ? null : Format.Date(lowest.Day), "success", "gauge"),
        };
        return View(new MeterDataViewModel(months, myMeters, chartMeter?.Id, usage, details, cards));
    }

    [HttpGet("alerts")]
    public async Task<IActionResult> Alerts(int page = 1, string? show = null, int alertPage = 1, CancellationToken ct = default)
    {
        int me = User.Id();
        bool unreadOnly = show == "unread";
        var listTask = notifications.ListAsync(
            new NotificationListQuery { UserId = me, Unread = unreadOnly ? true : null, Page = Math.Max(1, page), PageSize = PageSize }, ct);
        var unreadTask = notifications.UnreadCountAsync(me, ct);
        var meterAlertsTask = ApiSnapshot.ReadAsync(() => alerts.ListAsync(
            new AlertListQuery { Page = Math.Clamp(alertPage, 1, 10_000), PageSize = PageSize }, ct));
        await Task.WhenAll(listTask, unreadTask, meterAlertsTask);
        var meterAlerts = meterAlertsTask.Result.Data;
        if (meterAlerts is not null)
        {
            int lastPage = new PagerViewModel(meterAlerts.Page, meterAlerts.PageSize, meterAlerts.TotalCount).TotalPages;
            if (alertPage > lastPage) return LocalRedirect(UrlState.With(Request, ("alertPage", lastPage.ToString())));
        }
        return View(new AlertsViewModel(listTask.Result, unreadOnly, unreadTask.Result, meterAlerts));
    }
}
