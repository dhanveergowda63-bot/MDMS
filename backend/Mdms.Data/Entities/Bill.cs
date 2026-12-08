namespace Mdms.Data.Entities;

public class Bill
{
    public int BillId { get; set; }
    public int CustomerId { get; set; }

    /// <summary>First day of the billed month.</summary>
    public DateOnly BillingMonth { get; set; }

    public decimal UnitsKwh { get; set; }
    public decimal Amount { get; set; }
    public decimal? EnergyCharge {get;set;}
    public decimal? FixedCharge {get;set;}
    public decimal? TaxAmount {get;set;}
    public decimal LateFee {get;set;}
    public DateTimeOffset? ReminderSentAt {get;set;}
    public DateOnly GeneratedOn { get; set; }
    public DateOnly DueDate { get; set; }
    public string Status { get; set; } = BillStatus.Pending;
    public DateOnly? PaidOn { get; set; }

    public User Customer { get; set; } = null!;

    public ICollection<BillDay> Days { get; set; } = [];
}
