namespace Mdms.Data.Entities;

public class Alert
{
    public int AlertId { get; set; }
    public int MeterId { get; set; }
    public string Type { get; set; } = null!;
    public string Severity { get; set; } = null!;
    public string Status { get; set; } = AlertStatus.Open;
    public string Message { get; set; } = null!;
    /// What the rule measured: kWh for consumption alerts, events for abnormal reading; null on older alerts.
    public decimal? ObservedValue { get; set; }

    /// The zone threshold the value was compared with; null on older alerts.
    public decimal? Threshold { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public int? StatusChangedBy { get; set; }
    public DateTimeOffset? StatusChangedAt { get; set; }
    public string? StatusChangeNote { get; set; }

    public Meter Meter { get; set; } = null!;
}
