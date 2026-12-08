using Mdms.Data.Entities;

namespace Mdms.Api.Features.Payments;

///What the customer must pay for a bill. The one place payments get the amount from.
public static class BillAmounts
{
    public const decimal LateFee = 25.00m;

    public static decimal AmountDue(Bill bill) =>
        bill.Status == BillStatus.Overdue ? bill.Amount + LateFee : bill.Amount;
}