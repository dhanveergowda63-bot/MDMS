using Mdms.Api.Features.Settings;

namespace Mdms.Api.Features.Auth;

/// <summary>The inactivity limit from Enterprise settings (Policies.AutoLogoutMinutes).</summary>
public sealed class SessionPolicy(SettingsQueries settings)
{
    // Used until an Enterprise admin saves the settings for the first time.
    public const int DefaultIdleMinutes = 30;

    public async Task<int> IdleMinutesAsync(CancellationToken ct)
    {
        int minutes = (await settings.GetEnterpriseAsync(ct))?.Policies.AutoLogoutMinutes ?? 0;
        return minutes > 0 ? minutes : DefaultIdleMinutes;
    }
}
