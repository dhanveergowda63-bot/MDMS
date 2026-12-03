namespace Mdms.Contracts.Users;

/// <summary>
/// GET and PUT /api/v1/users/{id}/notification-preferences.
/// Until a user saves their own, GET returns the Enterprise defaults.
/// </summary>
public sealed record NotificationPreferencesDto
{
    public bool Email { get; init; }
    public bool Sms { get; init; }
}
