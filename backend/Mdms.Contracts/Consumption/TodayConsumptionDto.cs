namespace Mdms.Contracts.Consumption;

/// <summary>
/// One five-minute window of the current India day. Only windows that have readings are returned,
/// so a missing window means "no readings", while ConsumptionKwh = 0 means "measured, nothing used".
/// </summary>
/// <param name="Time">Start of the window, in India time (+05:30).</param>
/// <param name="ConsumptionKwh">kWh used in this window: the sum of the readings' interval consumption.</param>
/// <param name="CumulativeConsumptionKwh">kWh used from India midnight up to the end of this window.</param>
/// <param name="ReadingCount">Readings received in this window.</param>
public sealed record TodayConsumptionPointDto(
    DateTimeOffset Time, decimal ConsumptionKwh, decimal CumulativeConsumptionKwh, int ReadingCount);

/// <summary>Electricity used today (India day, Asia/Kolkata) by a set of meters, in five-minute windows.</summary>
public sealed class TodayConsumptionDto
{
    public DateOnly Date { get; init; }
    public string TimeZone { get; init; } = "Asia/Kolkata";
    public int BucketMinutes { get; init; }
    /// <summary>Server time when the figures were read, in India time.</summary>
    public DateTimeOffset AsOf { get; init; }
    /// <summary>Equals the last point's CumulativeConsumptionKwh (0 when there are no readings).</summary>
    public decimal TotalConsumptionKwh { get; init; }
    public int ReportingMeterCount { get; init; }
    public int ReadingCount { get; init; }
    public DateTimeOffset? LastReadingAt { get; init; }
    public IReadOnlyList<TodayConsumptionPointDto> Points { get; init; } = [];
}

/// <summary>One zone's line in the enterprise comparison.</summary>
public sealed class ZoneTodayConsumptionDto
{
    public int ZoneId { get; init; }
    public string ZoneName { get; init; } = "";
    public string Status { get; init; } = "";
    public TodayConsumptionDto Consumption { get; init; } = new();
}

/// <summary>The enterprise total and every zone, read with the same day boundaries in one request.</summary>
public sealed class TodayConsumptionByZoneDto
{
    /// <summary>All zones together; its totals equal the sum of the zones below.</summary>
    public TodayConsumptionDto Enterprise { get; init; } = new();
    public IReadOnlyList<ZoneTodayConsumptionDto> Zones { get; init; } = [];
}
