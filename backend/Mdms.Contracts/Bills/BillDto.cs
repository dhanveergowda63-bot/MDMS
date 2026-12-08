namespace Mdms.Contracts.Bills;

public sealed record BillDto
{
    public int Id {get;init;}
    public int CustomerId {get;init;}
    public string CustomerName {get;init;} = string.Empty;
    public DateOnly Month {get;init;}
    public decimal UnitsKwh {get;init;}
    public decimal Amount {get;init;}
    public decimal AmountDue {get;init;}
    public DateOnly GeneratedOn {get;init;}
    public DateOnly DueDate {get;init;}
    public string Status {get;init;} = string.Empty;
    public DateOnly? PaidOn {get;init;}
}