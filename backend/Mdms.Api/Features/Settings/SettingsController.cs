using Mdms.Contracts.Settings;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Settings;

[ApiController]
[Produces("application/json")]
[Route("api/v1")]
public sealed class SettingsController(SettingsQueries queries, SettingsCommands commands, ICurrentUser user) : ControllerBase
{
    /// <summary>Saves a zone's alert thresholds and channels. 400 with field errors when invalid.</summary>
    /// <remarks>Enterprise may save any zone; a zone admin only their own (another zone answers 404).</remarks>
    [HttpPut("zones/{zoneId:int:min(1)}/settings")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneSettingsDto>> UpdateZone(int zoneId, UpdateZoneSettingsRequest request, CancellationToken ct)
    {
        if (!user.IsInRole(Roles.Enterprise) && user.RequireZoneId() != zoneId) return NotFound();
        var saved = await commands.UpdateZoneAsync(zoneId, request, ct);
        return saved is null ? NotFound() : saved;
    }

    /// <summary>Saves the enterprise policies, data retention, localisation and default channels.</summary>
    [HttpPut("enterprise-settings")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<EnterpriseSettingsDto>> UpdateEnterprise(UpdateEnterpriseSettingsRequest request, CancellationToken ct) =>
        await commands.UpdateEnterpriseAsync(request, ct);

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
}