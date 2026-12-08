using Mdms.Contracts.Zones;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.ViewModels.Enterprise;

public sealed record GeoMarkerViewModel(int Id, string Name, decimal Latitude, decimal Longitude);

public sealed record ZoneMapMarkerViewModel(
    GeoMarkerViewModel Point, string Location, string Status, int TotalCustomers, int TotalMeters, string DetailsUrl,
    int? UnresolvedCriticalAlerts, string CriticalAlertsUrl);

public sealed record ZoneMapViewModel(IReadOnlyList<ZoneMapMarkerViewModel> Markers, string? Error = null)
{
    public static ZoneMapViewModel FromZones(IEnumerable<ZoneDto> zones, IReadOnlyDictionary<int, int>? criticalByZone, string? error = null) =>
        new(zones.Where(zone => zone.Status == "Active"
                && zone.Latitude is >= -90 and <= 90 && zone.Longitude is >= -180 and <= 180)
            .DistinctBy(zone => zone.Id)
            .Select(zone => new ZoneMapMarkerViewModel(
                new(zone.Id, zone.Name, zone.Latitude, zone.Longitude),
                zone.Location, zone.Status, zone.TotalUsers, zone.TotalMeters, $"/enterprise/zones/{zone.Id}",
                criticalByZone?.TryGetValue(zone.Id, out int count) == true ? count : null, AlertLinks.EnterpriseCritical(zone.Id)))
            .ToList(), error);
}

public sealed record ZoneMapConsumptionViewModel(string? Month, decimal? Kwh);
public sealed record ZoneMapStatisticsViewModel(
    ZoneMapConsumptionViewModel? Consumption, string? ConsumptionError);
