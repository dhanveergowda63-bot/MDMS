using System.Text.Json;
using Mdms.Contracts.Settings;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Settings;

/// <summary>Saves zone and enterprise settings, and records each change in the audit log.</summary>
public sealed class SettingsCommands(MdmsDbContext db, SettingsQueries queries, TimeProvider clock, ICurrentUser user)
{
    /// <summary>Returns the saved settings, or null when the zone has no settings row.</summary>
    public async Task<ZoneSettingsDto?> UpdateZoneAsync(int zoneId, UpdateZoneSettingsRequest r, CancellationToken ct)
    {
        ZoneSettings? s = await db.ZoneSettings.FirstOrDefaultAsync(x => x.ZoneId == zoneId, ct);
        if (s is null) return null;

        s.HighConsumptionKwh = r.HighConsumptionKwh;
        s.LowConsumptionKwh = r.LowConsumptionKwh;
        s.AbnormalReadingsPerDay = r.AbnormalReadingsPerDay;
        s.InactiveMeterHours = r.InactiveMeterHours;
        s.NotifyEmail = r.Email;
        s.NotifySms = r.Sms;
        s.NotifyInApp = r.InApp;
        db.AuditLogs.Add(Audit(zoneId, "ZoneSettings", zoneId.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        await db.SaveChangesAsync(ct);
        return await queries.GetZoneAsync(zoneId, ct);
    }

    public async Task<EnterpriseSettingsDto> UpdateEnterpriseAsync(UpdateEnterpriseSettingsRequest r, CancellationToken ct)
    {
        EnterpriseSettingsDto dto = r.ToDto();
        string json = JsonSerializer.Serialize(dto, JsonSerializerOptions.Web);

        EnterpriseSettings? row = await db.EnterpriseSettings.FirstOrDefaultAsync(ct);
        if (row is null) db.EnterpriseSettings.Add(new EnterpriseSettings { Settings = json });
        else row.Settings = json;
        db.AuditLogs.Add(Audit(null, "EnterpriseSettings", EnterpriseSettings.SingletonId.ToString(System.Globalization.CultureInfo.InvariantCulture)));

        await db.SaveChangesAsync(ct);
        return dto;
    }

    // Records who saved; UserId is empty only when the API runs with authentication switched off.
    private AuditLog Audit(int? zoneId, string resourceType, string resourceId) => new()
    {
        UserId = user.IsAuthenticated ? user.UserId : null,
        ZoneId = zoneId,
        LoggedAt = clock.GetUtcNow(),
        ActionType = "Edit",
        ResourceType = resourceType,
        ResourceId = resourceId,
        Status = AuditStatus.Success,
    };
}
