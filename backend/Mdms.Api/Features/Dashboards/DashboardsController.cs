using Mdms.Contracts.Dashboards;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Dashboards;

[ApiController]
[Produces("application/json")]
[Route("api/v1/dashboards")]
public sealed class DashboardsController(DashboardQueries queries) : ControllerBase
{
    [HttpGet("customer/{customerId:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CustomerDashboardDto>> GetCustomer(int customerId, CancellationToken ct)
    {
        var dashboard = await queries.GetCustomerAsync(customerId, ct);
        return dashboard is null ? NotFound() : dashboard;
    }

    [HttpGet("zone/{zoneId:int:min(1)}")]
    public async Task<ActionResult<ZoneDashboardDto>> GetZone(int zoneId, CancellationToken ct)
    {
        var dashboard = await queries.GetZoneAsync(zoneId, ct);
        return dashboard is null ? NotFound() : dashboard;
    }

    [HttpGet("enterprise")]
    [Authorize(Policy = Policies.Enterprise)]
    public async Task<ActionResult<EnterpriseDashboardDto>> GetEnterprise(CancellationToken ct) =>
        await queries.GetEnterpriseAsync(ct);
}