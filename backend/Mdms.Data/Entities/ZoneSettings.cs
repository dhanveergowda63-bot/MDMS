namespace Mdms.Data.Entities;

/// <summary>Alert thresholds and channels, one row per zone.</summary>
public class ZoneSettings
{
    public int ZoneId { get; set; }
    public decimal HighConsumptionKwh { get; set; }
    public decimal LowConsumptionKwh { get; set; }
    public int AbnormalReadingsPerDay { get; set; }
    public int InactiveMeterHours { get; set; }
    public bool NotifyEmail { get; set; } = true;
    public bool NotifySms { get; set; }
    public bool NotifyInApp { get; set; } = true;

    public Zone Zone { get; set; } = null!;
}
