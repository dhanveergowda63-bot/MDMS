using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Meters;

[ApiController]
[Produces("application/json")]
[Route("api/v1/meters")]
public sealed class MetersController(MeterQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MeterDto>>> List([FromQuery] MeterListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterDto>> Get(int id, CancellationToken ct)
    {
        var meter = await queries.GetAsync(id, ct);
        return meter is null ? NotFound() : meter;
    }
}