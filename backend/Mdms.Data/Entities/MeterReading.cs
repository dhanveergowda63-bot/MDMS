namespace Mdms.Data.Entities;

/// <summary>One reading; daily, hourly and zone totals are aggregated from these.</summary>
public class MeterReading
{
    public long ReadingId { get; set; }
    public int MeterId { get; set; }
    public DateTimeOffset ReadAt { get; set; }
    public decimal RegisterKwh { get; set; }
    public decimal ConsumptionKwh { get; set; }
    public string Source { get; set; } = ReadingSource.SmartMeter;
    public string? Notes { get; set; }

    public Meter Meter { get; set; } = null!;
}
