using System.Globalization;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Notifications;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Bills;

public sealed record BillDueResult(int Overdue, int Reminded);

/// <summary>
/// Marks unpaid bills past their due date as Overdue with the late fee, and reminds customers
/// of bills due soon. Each bill is changed with a conditional UPDATE, so two runs at the same
/// time (two API instances) still notify a customer only once.
/// </summary>
public sealed class BillDueProcessor(
    MdmsDbContext db,
    IOptions<TariffOptions> tariffOptions,
    IOptions<BillDueOptions> dueOptions,
    AuditWriter audit,
    NotificationService notifications,
    TimeProvider clock)
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public async Task<BillDueResult> RunAsync(CancellationToken ct)
    {
        DateTimeOffset now = clock.GetUtcNow();
        DateOnly today = DateOnly.FromDateTime(now.ToOffset(Ist).DateTime);
        decimal lateFee = tariffOptions.Value.LateFee;

        int overdue = 0;
        var pastDue = await db.Bills.AsNoTracking()
            .Where(b => b.Status == BillStatus.Pending && b.DueDate < today)
            .Select(b => new { b.BillId, b.CustomerId, b.BillingMonth, b.DueDate, b.Amount })
            .ToListAsync(ct);
        foreach (var bill in pastDue)
        {
            // Only if it is still Pending: it may have been paid, or another run got it first.
            int changed = await db.Bills
                .Where(b => b.BillId == bill.BillId && b.Status == BillStatus.Pending)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(b => b.Status, BillStatus.Overdue)
                    .SetProperty(b => b.LateFee, lateFee), ct);
            if (changed == 0)
            {
                continue;
            }
            overdue++;
            await notifications.NotifyAsync(bill.CustomerId, NotificationTypes.PaymentOverdue,
                Text($"Bill for {bill.BillingMonth:MMMM yyyy} is overdue"),
                Text($"It was due on {bill.DueDate:d MMM yyyy}. A late fee of Rs {lateFee:N2} was added; please pay Rs {bill.Amount + lateFee:N2}."),
                ct);
        }

        int reminded = 0;
        DateOnly remindUntil = today.AddDays(dueOptions.Value.ReminderDaysBefore);
        var dueSoon = await db.Bills.AsNoTracking()
            .Where(b => b.Status == BillStatus.Pending && b.ReminderSentAt == null
                && b.DueDate >= today && b.DueDate <= remindUntil)
            .Select(b => new { b.BillId, b.CustomerId, b.BillingMonth, b.DueDate, b.Amount })
            .ToListAsync(ct);
        foreach (var bill in dueSoon)
        {
            int changed = await db.Bills
                .Where(b => b.BillId == bill.BillId && b.ReminderSentAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(b => b.ReminderSentAt, now), ct);
            if (changed == 0)
            {
                continue;
            }
            reminded++;
            await notifications.NotifyAsync(bill.CustomerId, NotificationTypes.PaymentDueSoon,
                Text($"Bill for {bill.BillingMonth:MMMM yyyy} is due soon"),
                Text($"Rs {bill.Amount:N2} is due on {bill.DueDate:d MMM yyyy}."),
                ct);
        }

        if (overdue + reminded > 0)
        {
            audit.Add("Process due bills", "Bill", $"{overdue} overdue, {reminded} reminded", zoneId: null);
            await db.SaveChangesAsync(ct);
        }
        return new BillDueResult(overdue, reminded);
    }

    private static string Text(FormattableString text) => text.ToString(CultureInfo.InvariantCulture);
}