namespace Mdms.Data.Entities;

public class BillDay
{
    public long BillDayId { get; set; }
    public int BillId{get;set;}
    public int MeterId { get; set; }
    public DateOnly Day { get; set; }
    public decimal ReadingKwh { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public decimal Cost { get; set; }

    public Bill Bill { get; set; } = null!;
    public Meter Meter { get; set; } = null!;
}