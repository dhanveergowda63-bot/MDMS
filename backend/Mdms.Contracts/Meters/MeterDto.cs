namespace Mdms.Contracts.Meters;

public sealed record MeterDto
{
    public int Id {get;init;}
    public string MeterNumber {get;init;} = string.Empty;
    public int OwnerId {get;init;}
    public string OwnerName {get;init;} = string.Empty;
    public int ZoneId {get;init;}
    public string ZoneName {get;init;} = string.Empty;
    public string Address {get;init;} = string.Empty;
    public string Status {get;init;} = string.Empty;
    public string TariffCategory {get; init;} = string.Empty;
    public DateOnly InstalledOn {get; init;}
    public decimal? Latitude {get; init;}
    public decimal? Longitude {get; init;}
    public decimal? LastReadingKwh {get;init;}
    public DateTimeOffset? LastReadingAt {get;init;}
}