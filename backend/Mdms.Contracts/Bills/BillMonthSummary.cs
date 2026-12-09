using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Bills;

public sealed class BillMonthQuery
{
    [Range(2000, 2100)]
    public int Year { get; init; }

    [Range(1, 12)]
    public int Month { get; init; }
}

/// <summary>One billing month for the Enterprise billing page and dashboard.</summary>
public sealed class BillMonthSummaryDto
{
    public DateOnly Month { get; init; }
    public int Bills { get; init; }
    public int Pending { get; init; }
    public int Paid { get; init; }
    public int Overdue { get; init; }

    // Amount + LateFee of all bills of the month.
    public decimal Billed { get; init; }
    // Bills with status Paid.
    public decimal Collected { get; init; }
    // Bills with status Pending or Overdue.
    public decimal Outstanding { get; init; }
}