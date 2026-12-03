using System.Text.Json;
using Mdms.Contracts.Settings;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Settings;

[ApiController]
[Produces("application/json")]
[Route("api/v1")]
public sealed class SettingsController(SettingsQueries queries, MdmsDbContext db, ICurrentUser user) : ControllerBase
{
    [HttpGet("zones/{zoneId:int:min(1)}/settings")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneSettingsDto>> GetZone(int zoneId, CancellationToken ct)
    {
        var settings = await queries.GetZoneAsync(zoneId, ct);
        return settings is null ? NotFound() : settings;
    }

    [HttpGet("enterprise-settings")]
    public async Task<ActionResult<EnterpriseSettingsDto>> GetEnterprise(CancellationToken ct)
    {
        var settings = await queries.GetEnterpriseAsync(ct);
        return settings is null ? NotFound() : settings;
    }

    [HttpPut("zones/{zoneId:int:min(1)}/settings")]
    [Authorize(Policy = Policies.ZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneSettingsDto>> UpdateZone(int zoneId, UpdateZoneSettingsRequest request, CancellationToken ct)
    {
        if(zoneId != user.RequireZoneId())
        {
            return NotFound();
        }
        if(request.LowConsumptionKwh >= request.HighConsumptionKwh)
        {
            ModelState.AddModelError(nameof(request.LowConsumptionKwh), "Must be lower than the high-consumption threshold.");
        }
        if(!request.Email && !request.Sms && !request.InApp)
        {
            ModelState.AddModelError(nameof(request.InApp), "Keep at least one notification channel on.");
        }
        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        
        var s = await db.ZoneSettings.FirstOrDefaultAsync(x => x.ZoneId == zoneId, ct);
        if (s is null) { s = new ZoneSettings { ZoneId = zoneId }; db.ZoneSettings.Add(s); }

        s.HighConsumptionKwh = request.HighConsumptionKwh!.Value;
        s.LowConsumptionKwh = request.LowConsumptionKwh!.Value;
        s.AbnormalReadingsPerDay = request.AbnormalReadingsPerDay!.Value;
        s.InactiveMeterHours = request.InactiveMeterHours!.Value;
        s.NotifyEmail = request.Email;  s.NotifySms = request.Sms;  s.NotifyInApp = request.InApp;
            await db.SaveChangesAsync(ct);
        
        return (await queries.GetZoneAsync(zoneId, ct))!;
    }

    [HttpPut("enterprise-settings")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EnterpriseSettingsDto>> UpdateEnterprise(UpdateEnterpriseSettingsRequest request, CancellationToken ct)
    {
        if(!TimeZoneInfo.TryFindSystemTimeZoneById(request.TimeZone, out _))
        {
            ModelState.AddModelError(nameof(request.TimeZone), "Unknown time zone.");
        }
        if (!request.Email && !request.Sms && !request.InApp)
        {
            ModelState.AddModelError(nameof(request.InApp), "Keep at least one notification channel on.");
        }

        if (!ModelState.IsValid)
        {
            return ValidationProblem(ModelState);
        }
        
        var dto = new EnterpriseSettingsDto
        {
            DataRetention = new DataRetentionDto { MeterReadingsMonths = request.MeterReadingsMonths!.Value, AlertsMonths = request.AlertsMonths!.Value },
            Policies = new PoliciesDto { AutoLogoutMinutes = request.AutoLogoutMinutes!.Value, AuditLogRetentionDays = request.AuditLogRetentionDays!.Value },
            Localisation = new LocalisationDto { TimeZone = request.TimeZone, DefaultLanguage = request.DefaultLanguage, Currency = request.Currency },
            NotificationDefaults = new ChannelsDto { Email = request.Email, Sms = request.Sms, InApp = request.InApp },
        };
        
        var row = await db.EnterpriseSettings.FirstOrDefaultAsync(ct);
        if (row is null) { row = new EnterpriseSettings(); db.EnterpriseSettings.Add(row); }
        
        row.Settings = JsonSerializer.Serialize(dto, JsonSerializerOptions.Web);
        await db.SaveChangesAsync(ct);
        
        return dto;
    }
}