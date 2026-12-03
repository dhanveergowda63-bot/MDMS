namespace Mdms.Contracts.Settings;

// Stored as one JSON document in enterprise_settings.settings; property names match that JSON.
public sealed record EnterpriseSettingsDto
{
    public DataRetentionDto DataRetention { get; init; } = new();
    public PoliciesDto Policies { get; init; } = new();
    public LocalisationDto Localisation { get; init; } = new();

    // Same shape as a zone's channels: email, sms, inApp.
    public ChannelsDto NotificationDefaults { get; init; } = new();
}
