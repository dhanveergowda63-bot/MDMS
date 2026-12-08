using Mdms.Data.Entities;

namespace Mdms.Api.Features.Payments;

/// What the customer must pay for a bill. The one place payments get the amount from.
/// The late fee is stored on the bill by billing (from the tariff) when it becomes overdue; it is 0 otherwise.
public static class BillAmounts
{
    public static decimal AmountDue(Bill bill) => bill.Amount + bill.LateFee;
}
