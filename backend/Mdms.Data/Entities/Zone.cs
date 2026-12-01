namespace Mdms.Data.Entities;

public class Zone
{
    public int ZoneId { get; set; }
    public string Name { get; set; } = null!;
    public string Location { get; set; } = null!;
    public string Pincode { get; set; } = null!;
    public string? Description { get; set; }
    public decimal Latitude { get; set; }
    public decimal Longitude { get; set; }
    public string Status { get; set; } = ActiveStatus.Active;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? DeactivatedAt { get; set; }

    public ZoneSettings? Settings { get; set; }
    public ICollection<User> Users { get; set; } = [];
    public ICollection<Meter> Meters { get; set; } = [];
}
