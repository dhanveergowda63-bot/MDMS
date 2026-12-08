using Mdms.Contracts.Consumption;

namespace Mdms.Contracts.Dashboards;

public sealed record ZoneDashboardDto
{
    public int ZoneId { get; init; }
    public string ZoneName { get; init; } = string.Empty;

    public int TotalMeters { get; init; }
    public int ActiveMeters { get; init; }

    // Open and Acknowledged alerts.
    public int PendingAlerts { get; init; }
    public int? CriticalAlerts { get; init; }
    public int? MetersWithCriticalAlerts { get; init; }

    // Only meters with unresolved alerts need a row.
    public IReadOnlyList<ZoneMeterAlertDto>? MeterAlerts { get; init; }

    // Average daily kWh per meter: the latest month vs the days before it in History.
    // Null when there is not enough data to compare.
    public decimal? ThisMonthAvgKwhPerMeter { get; init; }
    public decimal? BaselineAvgKwhPerMeter { get; init; }
    public decimal? ChangePercent { get; init; }

    // Up to 90 days, oldest first, ending on the newest day with readings.
    public IReadOnlyList<ZoneDailyConsumptionDto> History { get; init; } = [];
}

public sealed record ZoneMeterAlertDto
{
    public int MeterId { get; init; }
    public int UnresolvedAlerts { get; init; }
    public int OpenCritical { get; init; }
    public int AcknowledgedCritical { get; init; }
    public int Warnings { get; init; }
    public LatestMeterAlertDto? LatestAlert { get; init; }
}

public sealed record LatestMeterAlertDto(string Type, string Message, string Severity, string Status, DateTimeOffset CreatedAt);
