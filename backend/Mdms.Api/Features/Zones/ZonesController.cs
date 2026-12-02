using System.Globalization;
using System.Runtime.CompilerServices;
using Mdms.Contracts.Common;
using Mdms.Contracts.Zones;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Zones;

[ApiController]
[Produces("application/json")]
[Route("api/v1/zones")]
public sealed class ZonesController(ZoneQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<ZoneDto>>> List([FromQuery] ZoneListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneDto>> Get(int id, CancellationToken ct)
    {
        var zone = await queries.GetAsync(id, ct);
        return zone is null ? NotFound() : zone;
    }
}