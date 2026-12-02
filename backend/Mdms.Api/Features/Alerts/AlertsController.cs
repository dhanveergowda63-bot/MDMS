using Mdms.Contracts.Common;
using Mdms.Contracts.Alerts;
using Microsoft.AspNetCore.Mvc;


namespace Mdms.Api.Features.Alerts;

[ApiController]
[Produces("application/json")]
[Route("api/v1/alerts")]
public sealed class AlertsController(AlertQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AlertDto>>> List([FromQuery] AlertListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AlertDto>> Get(int id, CancellationToken ct)
    {
        var alert = await queries.GetAsync(id, ct);
        return alert is null ? NotFound() : alert;
    }
}