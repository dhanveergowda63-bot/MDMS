namespace Mdms.Contracts.Settings;

public sealed record DataRetentionDto
{
    public int MeterReadingsMonths { get; init; }
    public int AlertsMonths { get; init; }
}
