namespace Mdms.Contracts.Zones;

public sealed record ZoneDto
{
    public int Id {get;init;}
    public string Name {get;init;} = string.Empty;
    public string Location {get;init;} = string.Empty;
    public string Pincode {get;init;} = string.Empty;
    public decimal Latitude {get;init;}
    public decimal Longitude {get;init;}
    public string? Description {get;init;}
    public int? AdminId {get;init;}
    public string? AdminName {get;init;}
    public string Status {get;init;} = string.Empty;
    public int TotalMeters {get;init;}
    public int TotalUsers {get;init;}
}