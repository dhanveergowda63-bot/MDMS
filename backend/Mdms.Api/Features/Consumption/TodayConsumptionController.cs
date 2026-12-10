using Mdms.Contracts.Consumption;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Consumption;

/// <summary>
/// Today's cumulative consumption (India day, five-minute windows) for the live dashboard charts.
/// Read-only. The scope always comes from the token: a customer only gets their own meters and a
/// zone admin only their zone, whatever id is in the URL (outside the scope = 404).
/// </summary>
[ApiController]
[Produces("application/json")]
public sealed class TodayConsumptionController(TodayConsumptionQueries queries, ICurrentUser user) : ControllerBase
{
    /// <summary>Every meter the caller may see: a customer's meters, a zone admin's zone, or the whole enterprise.</summary>
    [HttpGet("api/v1/dashboards/consumption/today")]
    public async Task<ActionResult<TodayConsumptionDto>> GetMine(CancellationToken ct) =>
        await queries.GetForCallerAsync(ct);

    /// <summary>The enterprise total and one series per zone (all zones, from the database).</summary>
    [HttpGet("api/v1/dashboards/consumption/today/by-zone")]
    [Authorize(Policy = Policies.Enterprise)]
    public async Task<ActionResult<TodayConsumptionByZoneDto>> GetByZone(CancellationToken ct) =>
        await queries.GetByZoneAsync(ct);

    [HttpGet("api/v1/dashboards/zone/{zoneId:int:min(1)}/consumption/today")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TodayConsumptionDto>> GetZone(int zoneId, CancellationToken ct)
    {
        if (!user.IsInRole(Roles.Enterprise) && user.ZoneId != zoneId) return NotFound();
        var today = await queries.GetZoneAsync(zoneId, ct);
        return today is null ? NotFound() : today;
    }

    [HttpGet("api/v1/meters/{meterId:int:min(1)}/consumption/today")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<TodayConsumptionDto>> GetMeter(int meterId, CancellationToken ct)
    {
        var today = await queries.GetMeterAsync(meterId, ct);
        return today is null ? NotFound() : today;
    }
}
