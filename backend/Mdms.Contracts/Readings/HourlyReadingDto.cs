namespace Mdms.Contracts.Readings;

public sealed record HourlyReadingDto
{
    public int Hour {get;init;}
    public decimal ReadingKwh {get;init;}
    public decimal ConsumptionKwh {get;init;}
}