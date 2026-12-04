namespace Mdms.Contracts.Consumption;

// One hour (India time) of a zone on one day: all its meters added up.
public sealed record ZoneHourlyConsumptionDto
{
    public int Hour { get; init; }
    public decimal TotalKwh { get; init; }

    // Meters that sent at least one reading in that hour.
    public int MeterCount { get; init; }
}
