namespace Mdms.Contracts.Settings;

public sealed record LocalisationDto
{
    public string TimeZone { get; init; } = string.Empty;
    public string DefaultLanguage { get; init; } = string.Empty;
    public string Currency { get; init; } = string.Empty;
}
