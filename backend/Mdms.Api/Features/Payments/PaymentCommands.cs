using System.Globalization;
using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Notifications;
using Mdms.Contracts.Payments;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Payments;

/// Pays the caller's own bill through the payment gateway.
public sealed class PaymentCommands(
    MdmsDbContext db,
    ICurrentUser user,
    IPaymentGateway gateway,
    AuditWriter audit,
    NotificationService notifications,
    TimeProvider clock,
    ILogger<PaymentCommands> logger)
{
    public async Task<CommandResult<PaymentDto>> PayAsync(int billId, PayBillRequest request, CancellationToken ct)
    {
        int customerId = user.UserId;

        string? method = PaymentMethod.All.FirstOrDefault(m => string.Equals(m, request.Method, StringComparison.OrdinalIgnoreCase));
        if (method is null)
            return CommandResult<PaymentDto>.Invalid(nameof(request.Method), "Choose UPI, Card or NetBanking.");

        // Same key again (double click, page refresh): return the first result, never pay twice.
        Payment? earlier = await db.Payments.AsNoTracking()
            .Include(p => p.Bill)
            .FirstOrDefaultAsync(p => p.CustomerId == customerId && p.IdempotencyKey == request.IdempotencyKey, ct);
        if (earlier is not null)
            return CommandResult<PaymentDto>.Ok(ToDto(earlier, earlier.Bill.BillingMonth));

        // Only the caller's own bill; someone else's bill looks like "not found".
        Bill? bill = await db.Bills.FirstOrDefaultAsync(b => b.BillId == billId && b.CustomerId == customerId, ct);
        if (bill is null)
            return CommandResult<PaymentDto>.NotFound();
        if (bill.Status == BillStatus.Paid)
            return CommandResult<PaymentDto>.Conflict("This bill is already paid.");

        // The amount always comes from the server, never from the form.
        decimal amount = BillAmounts.AmountDue(bill);
        GatewayResult charge = await gateway.ChargeAsync(amount, method, request.TestOutcome, ct);
        DateTimeOffset now = clock.GetUtcNow();

        var payment = new Payment
        {
            BillId = bill.BillId,
            CustomerId = customerId,
            Amount = amount,
            Method = method,
            Status = charge.Success ? PaymentStatus.Success : PaymentStatus.Failed,
            TransactionId = charge.TransactionId,
            FailureReason = charge.FailureReason,
            IdempotencyKey = request.IdempotencyKey,
            CreatedAt = now,
        };
        db.Payments.Add(payment);

        if (charge.Success)
        {
            bill.Status = BillStatus.Paid;
            bill.PaidOn = DateOnly.FromDateTime(now.UtcDateTime);
        }

        audit.Add("Payment", "Bill", bill.BillId, user.ZoneId,
            charge.Success ? AuditStatus.Success : AuditStatus.Failed);

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // Two Pay clicks at the same moment: the unique indexes let only one through.
            logger.LogWarning(ex, "Payment for bill {BillId} rejected as a duplicate", bill.BillId);
            db.ChangeTracker.Clear();
            return CommandResult<PaymentDto>.Conflict("This bill is already paid or a payment is in progress.");
        }

        string month = bill.BillingMonth.ToString("MMM yyyy", CultureInfo.InvariantCulture);
        string rupees = amount.ToString("0.00", CultureInfo.InvariantCulture);
        if (charge.Success)
        {
            await notifications.NotifyAsync(customerId, NotificationTypes.PaymentReceived,
                $"Payment received for {month}",
                $"We received Rs {rupees} for your {month} bill. Transaction ID {charge.TransactionId}.", ct);
        }
        else
        {
            await notifications.NotifyAsync(customerId, NotificationTypes.PaymentFailed,
                $"Payment failed for {month}",
                $"Your payment of Rs {rupees} for {month} did not go through. No money was taken. Please try again.", ct);
        }

        return CommandResult<PaymentDto>.Ok(ToDto(payment, bill.BillingMonth));
    }

    internal static PaymentDto ToDto(Payment p, DateOnly billMonth) => new()
    {
        Id = p.PaymentId,
        BillId = p.BillId,
        BillMonth = billMonth,
        Amount = p.Amount,
        Method = p.Method,
        Status = p.Status,
        TransactionId = p.TransactionId,
        Message = p.FailureReason,
        CreatedAt = p.CreatedAt,
    };
}