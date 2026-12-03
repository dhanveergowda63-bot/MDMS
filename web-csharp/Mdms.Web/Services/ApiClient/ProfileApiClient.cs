using Mdms.Contracts.Profile;
using Mdms.Contracts.Users;

namespace Mdms.Web.Services.ApiClient;

/// <summary>/api/v1/me: the signed-in user's own account. The API takes the id from the token.</summary>
public sealed class ProfileApiClient(HttpClient http, ILogger<ProfileApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<UserDto> GetAsync(CancellationToken ct = default) =>
        GetAsync<UserDto>("api/v1/me", null, ct);

    /// <summary>Saves name and phone. The email is the login and is not changed here.</summary>
    public Task<UserDto> SaveAsync(UpdateProfileRequest request, CancellationToken ct = default) =>
        PutAsync<UserDto>("api/v1/me", request, ct);

    /// <summary>204 on success; ApiValidationException when the current password is wrong or the new one breaks the rules.</summary>
    public Task ChangePasswordAsync(ChangePasswordRequest request, CancellationToken ct = default) =>
        PutAsync("api/v1/me/password", request, ct);

    /// <summary>Saved Email/SMS choices, or the Enterprise defaults until the user saves.</summary>
    public Task<NotificationPreferencesDto> PreferencesAsync(CancellationToken ct = default) =>
        GetAsync<NotificationPreferencesDto>("api/v1/me/notification-preferences", null, ct);

    public Task<NotificationPreferencesDto> SavePreferencesAsync(NotificationPreferencesDto prefs, CancellationToken ct = default) =>
        PutAsync<NotificationPreferencesDto>("api/v1/me/notification-preferences", prefs, ct);
}
