namespace Mdms.Contracts.Zones;

/// <summary>GET /api/v1/zones/{id}/impact: what a deactivation of the zone would affect.</summary>
public sealed class ZoneImpactDto
{
    public int ActiveMeters { get; init; }
    public int ActiveCustomers { get; init; }
}
