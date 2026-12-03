using Mdms.Contracts.Bills;
using Mdms.Contracts.Meters;

namespace Mdms.Contracts.Dashboards;

public sealed record CustomerDashboardDto
{
    public int CustomerId { get; init; }
    public string CustomerName { get; init; } = string.Empty;

    // The meter the dashboard shows: the first active one, else any. Null when the customer has none.
    public MeterDto? Meter { get; init; }

    // Newest day with readings; "this month" is counted from its 1st up to this day.
    public DateOnly? LatestReadingDate { get; init; }
    public decimal MonthToDateKwh { get; init; }

    public BillDto? CurrentBill { get; init; }
    public BillDto? LastPaidBill { get; init; }

    // Pending and Overdue bills.
    public int UnpaidCount { get; init; }
    public decimal UnpaidAmount { get; init; }
}
