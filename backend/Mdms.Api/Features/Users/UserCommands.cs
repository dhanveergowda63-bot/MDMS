using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using Mdms.Api.Features.Settings;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Users;

public enum ProfileUpdateResult { Saved, NotFound, EmailTaken }

/// <summary>Saves a user's profile and notification preferences, with an audit entry for each change.</summary>
public sealed class UserCommands(MdmsDbContext db, SettingsQueries settings, TimeProvider clock)
{
    // Where the preferences live inside users.settings (jsonb).
    private const string PrefsKey = "notificationPreferences";

    public async Task<(ProfileUpdateResult Result, User? User)> UpdateProfileAsync(int id, UpdateProfileRequest r, CancellationToken ct)
    {
        User? user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct);
        if (user is null) return (ProfileUpdateResult.NotFound, null);

        // Emails are stored lower-case and must be unique (unique index on users.email).
        string email = r.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email && u.UserId != id, ct))
            return (ProfileUpdateResult.EmailTaken, null);

        user.Name = r.Name.Trim();
        user.Email = email;
        user.Phone = string.IsNullOrWhiteSpace(r.Phone) ? null : r.Phone.Trim();
        db.AuditLogs.Add(Audit(user, "User"));

        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // Someone took the email between the check and the save.
            return (ProfileUpdateResult.EmailTaken, null);
        }
        return (ProfileUpdateResult.Saved, user);
    }

    /// <summary>The user's saved preferences, or the Enterprise defaults. Null when the user does not exist.</summary>
    public async Task<NotificationPreferencesDto?> GetPreferencesAsync(int id, CancellationToken ct)
    {
        string? json = await db.Users.AsNoTracking().Where(u => u.UserId == id).Select(u => u.Settings).FirstOrDefaultAsync(ct);
        if (json is null) return null;

        if (JsonNode.Parse(json)?[PrefsKey] is JsonNode saved)
            return saved.Deserialize<NotificationPreferencesDto>(JsonSerializerOptions.Web);

        var defaults = (await settings.GetEnterpriseAsync(ct))?.NotificationDefaults;
        return new NotificationPreferencesDto { Email = defaults?.Email ?? true, Sms = defaults?.Sms ?? false };
    }

    public async Task<NotificationPreferencesDto?> UpdatePreferencesAsync(int id, NotificationPreferencesDto prefs, CancellationToken ct)
    {
        User? user = await db.Users.FirstOrDefaultAsync(u => u.UserId == id, ct);
        if (user is null) return null;

        // Keep anything else stored in users.settings; only replace the preferences.
        JsonObject root = JsonNode.Parse(string.IsNullOrWhiteSpace(user.Settings) ? "{}" : user.Settings) as JsonObject ?? [];
        root[PrefsKey] = JsonSerializer.SerializeToNode(prefs, JsonSerializerOptions.Web);
        user.Settings = root.ToJsonString();
        db.AuditLogs.Add(Audit(user, "NotificationPreferences"));

        await db.SaveChangesAsync(ct);
        return prefs;
    }

    private AuditLog Audit(User user, string resourceType) => new()
    {
        UserId = user.UserId,
        ZoneId = user.ZoneId,
        LoggedAt = clock.GetUtcNow(),
        ActionType = "Edit",
        ResourceType = resourceType,
        ResourceId = user.UserId.ToString(CultureInfo.InvariantCulture),
        Status = AuditStatus.Success,
    };
}
