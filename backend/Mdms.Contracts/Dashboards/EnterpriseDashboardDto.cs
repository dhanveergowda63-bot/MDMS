using Mdms.Contracts.Alerts;

namespace Mdms.Contracts.Dashboards;

public sealed record EnterpriseDashboardDto
{
    public int TotalZones { get; init; }
    public int TotalMeters { get; init; }
    public int? ActiveZones { get; init; }
    public int? ActiveMeters { get; init; }

    public int? UnresolvedAlerts { get; init; }
    // Critical alerts that are Open or Acknowledged.
    public int CriticalAlerts { get; init; }

    // Every zone is listed, including zones with zero unresolved critical alerts.
    public IReadOnlyDictionary<int, int>? UnresolvedCriticalByZone { get; init; }

    // Average kWh per day of each zone over the last 30 days with data. Every zone is listed.
    public IReadOnlyList<ZoneAverageDto> AverageDailyByZone { get; init; } = [];

    // The 5 newest unresolved critical alerts.
    public IReadOnlyList<AlertDto> RecentCriticalAlerts { get; init; } = [];
}

public sealed record ZoneAverageDto
{
    public int ZoneId { get; init; }
    public string ZoneName { get; init; } = string.Empty;
    public decimal AvgDailyKwh { get; init; }
}
