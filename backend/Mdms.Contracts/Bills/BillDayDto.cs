namespace Mdms.Contracts.Bills;

public sealed record BillDayDto
{
    public DateOnly Day {get;init;}
    public string MeterNumber {get;init;} = string.Empty;
    public decimal ReadingKwh {get;init;}
    public decimal ConsumptionKwh {get;init;}
    public decimal Cost {get;init;}
}