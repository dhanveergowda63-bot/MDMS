using Mdms.Contracts.Payments;
using Mdms.Data;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Payments;

/// The caller's own payment history, newest first.
public sealed class PaymentQueries(MdmsDbContext db, ICurrentUser user)
{
    public async Task<List<PaymentDto>> ListMineAsync(CancellationToken ct)
    {
        int customerId = user.UserId;
        return await db.Payments.AsNoTracking()
            .Where(p => p.CustomerId == customerId)
            .OrderByDescending(p => p.CreatedAt)
            .Take(100)
            .Select(p => new PaymentDto
            {
                Id = p.PaymentId,
                BillId = p.BillId,
                BillMonth = p.Bill.BillingMonth,
                Amount = p.Amount,
                Method = p.Method,
                Status = p.Status,
                TransactionId = p.TransactionId,
                Message = p.FailureReason,
                CreatedAt = p.CreatedAt,
            })
            .ToListAsync(ct);
    }
}