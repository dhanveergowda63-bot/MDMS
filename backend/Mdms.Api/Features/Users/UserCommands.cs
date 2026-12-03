using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mdms.Api.Features.Settings;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Users;

/// <summary>Reads and saves a user's notification preferences, with an audit entry for each change.</summary>
public sealed class UserCommands(MdmsDbContext db, SettingsQueries settings, TimeProvider clock)
{
    // Where the preferences live inside users.settings (jsonb).
    private const string PrefsKey = "notificationPreferences";

    /// <summary>The user's saved preferences, or the Enterprise defaults. Null when the user does not exist.</summary>
    public async Task<NotificationPreferencesDto?> GetPreferencesAsync(int userId, CancellationToken ct)
    {
        string? json = await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.Settings).FirstOrDefaultAsync(ct);
        if (json is null) return null;

        if (JsonNode.Parse(json)?[PrefsKey] is JsonNode saved)
            return saved.Deserialize<NotificationPreferencesDto>(JsonSerializerOptions.Web);

        var defaults = (await settings.GetEnterpriseAsync(ct))?.NotificationDefaults;
        return new NotificationPreferencesDto { Email = defaults?.Email ?? true, Sms = defaults?.Sms ?? false };
    }

    public async Task<NotificationPreferencesDto?> UpdatePreferencesAsync(int userId, NotificationPreferencesDto prefs, CancellationToken ct)
    {
        User? user = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (user is null) return null;

        // Keep anything else stored in users.settings; only replace the preferences.
        JsonObject root = JsonNode.Parse(string.IsNullOrWhiteSpace(user.Settings) ? "{}" : user.Settings) as JsonObject ?? [];
        root[PrefsKey] = JsonSerializer.SerializeToNode(prefs, JsonSerializerOptions.Web);
        user.Settings = root.ToJsonString();
        db.AuditLogs.Add(new AuditLog
        {
            UserId = user.UserId,
            ZoneId = user.ZoneId,
            LoggedAt = clock.GetUtcNow(),
            ActionType = "Edit",
            ResourceType = "NotificationPreferences",
            ResourceId = user.UserId.ToString(CultureInfo.InvariantCulture),
            Status = AuditStatus.Success,
        });

        await db.SaveChangesAsync(ct);
        return prefs;
    }
}
