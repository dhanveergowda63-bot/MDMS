namespace Mdms.Data.Entities;

public class Meter
{
    public int MeterId { get; set; }
    public string MeterNumber { get; set; } = null!;
    public int OwnerId { get; set; }

    /// <summary>Must equal the owner's zone (composite FK to users).</summary>
    public int ZoneId { get; set; }

    public string Address { get; set; } = null!;
    public string TariffCategory { get; set; } = null!;
    public string Status { get; set; } = MeterStatus.Pending;
    public DateOnly InstalledOn { get; set; }

    /// <summary>Where the meter is installed; both set or both null (older meters have none).</summary>
    public decimal? Latitude { get; set; }
    public decimal? Longitude { get; set; }
    public DateTimeOffset? ActivatedAt { get; set; }
    public DateTimeOffset? DeactivatedAt { get; set; }

    public User Owner { get; set; } = null!;
    public Zone Zone { get; set; } = null!;
    public ICollection<MeterReading> Readings { get; set; } = [];
    public ICollection<Alert> Alerts { get; set; } = [];
}
