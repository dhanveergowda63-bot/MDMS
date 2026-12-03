namespace Mdms.Contracts.Readings;

public sealed record DailyReadingDto
{
    public DateOnly Date {get;init;}
    public decimal ReadingKwh {get;init;}
    public decimal ConsumptionKwh {get;init;}
}