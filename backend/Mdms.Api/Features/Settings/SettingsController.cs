using Mdms.Contracts.Settings;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Settings;

[ApiController]
[Produces("application/json")]
[Route("api/v1")]
public sealed class SettingsController(SettingsQueries queries) : ControllerBase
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
}