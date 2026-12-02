namespace Mdms.Contracts.Settings;

public sealed record ZoneSettingsDto
{
    public int ZoneId { get; init; }
    public ThresholdsDto Thresholds { get; init; } = new();
    public ChannelsDto Channels { get; init; } = new();
}
