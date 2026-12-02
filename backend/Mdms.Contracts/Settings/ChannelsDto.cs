namespace Mdms.Contracts.Settings;

public sealed record ChannelsDto
{
    public bool Email { get; init; }
    public bool Sms { get; init; }
    public bool InApp { get; init; }
}
