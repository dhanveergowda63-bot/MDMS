namespace Mdms.Contracts.Consumption;

// One day of a zone: all its meters added up.
public sealed record ZoneDailyConsumptionDto
{
    public DateOnly Date { get; init; }
    public decimal TotalKwh { get; init; }

    // Meters that sent at least one reading that day.
    public int MeterCount { get; init; }
    public decimal AvgKwhPerMeter { get; init; }
}
