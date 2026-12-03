using System.Text.Json;
using Mdms.Contracts.Settings;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Settings;

public sealed class SettingsQueries(MdmsDbContext db)
{
    public Task<ZoneSettingsDto?> GetZoneAsync(int zoneId, CancellationToken ct) =>
    db.ZoneSettings
        .AsNoTracking()
        .Where(s => s.ZoneId == zoneId)
        .Select(s => new ZoneSettingsDto
        {
            ZoneId = s.ZoneId,
            Thresholds = new ThresholdsDto
            {
                HighConsumptionKwh = s.HighConsumptionKwh,
                LowConsumptionKwh = s.LowConsumptionKwh,
                AbnormalReadingsPerDay = s.AbnormalReadingsPerDay,
                InactiveMeterHours = s.InactiveMeterHours
            },
            Channels = new ChannelsDto
            {
                Email = s.NotifyEmail,
                Sms = s.NotifySms,
                InApp = s.NotifyInApp
            },
        })
        .FirstOrDefaultAsync(ct);

    public async Task<EnterpriseSettingsDto?> GetEnterpriseAsync(CancellationToken ct)
    {
        var json = await db.EnterpriseSettings
            .AsNoTracking()
            .Select(s => s.Settings)
            .FirstOrDefaultAsync(ct);

        if(json == null)
        {
            return null;
        }

        return JsonSerializer.Deserialize<EnterpriseSettingsDto>(json, JsonSerializerOptions.Web);
    }
}