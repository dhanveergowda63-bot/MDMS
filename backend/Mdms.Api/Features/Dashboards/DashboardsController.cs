using Mdms.Contracts.Dashboards;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Dashboards;

[ApiController]
[Produces("application/json")]
[Route("api/v1/dashboards")]
public sealed class DashboardsController(DashboardQueries queries, ICurrentUser user) : ControllerBase
{
    [HttpGet("customer/{customerId:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDashboardDto>> GetCustomer(int customerId, CancellationToken ct)
    {
        var dashboard = await queries.GetCustomerAsync(customerId, ct);
        return dashboard is null ? NotFound() : dashboard;
    }

    [HttpGet("zone/{zoneId:int:min(1)}")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    public async Task<ActionResult<ZoneDashboardDto>> GetZone(int zoneId, CancellationToken ct)
    {
        if (ScopedZoneId(zoneId) is not { } scopedZoneId) return NotFound();
        var dashboard = await queries.GetZoneAsync(scopedZoneId, ct);
        return dashboard is null ? NotFound() : dashboard;
    }

    [HttpGet("zone/{zoneId:int:min(1)}/meter-alerts")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    public async Task<ActionResult<IReadOnlyList<ZoneMeterAlertDto>>> GetZoneMeterAlerts(int zoneId, CancellationToken ct)
    {
        if (ScopedZoneId(zoneId) is not { } scopedZoneId) return NotFound();
        return Ok(await queries.GetZoneMeterAlertsAsync(scopedZoneId, ct));
    }

    private int? ScopedZoneId(int zoneId) =>
        user.IsInRole(Roles.Enterprise) ? zoneId : user.ZoneId == zoneId ? user.RequireZoneId() : null;

    [HttpGet("enterprise")]
    [Authorize(Policy = Policies.Enterprise)]
    public async Task<ActionResult<EnterpriseDashboardDto>> GetEnterprise(CancellationToken ct, bool includeConsumption = true) =>
        await queries.GetEnterpriseAsync(ct, includeConsumption);
}
