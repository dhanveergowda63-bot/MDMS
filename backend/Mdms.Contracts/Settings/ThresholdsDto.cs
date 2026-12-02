namespace Mdms.Contracts.Settings;

public sealed record ThresholdsDto
{
    public decimal HighConsumptionKwh { get; init; }
    public decimal LowConsumptionKwh { get; init; }
    public int AbnormalReadingsPerDay { get; init; }
    public int InactiveMeterHours { get; init; }
}
