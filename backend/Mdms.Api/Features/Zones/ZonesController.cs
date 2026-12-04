using Mdms.Api.Common;
using Mdms.Contracts.Common;
using Mdms.Contracts.Zones;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Zones;

[ApiController]
[Produces("application/json")]
[Route("api/v1/zones")]
public sealed class ZonesController(ZoneQueries queries, ZoneCommands commands) : ControllerBase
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

    [HttpGet("{id:int:min(1)}/impact")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<ZoneImpactDto>> GetImpact(int id, CancellationToken ct)
    {
        var impact = await queries.ImpactAsync(id, ct);
        return impact is null ? NotFound() : impact;
    }

    [HttpPost]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ZoneDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ZoneDto>> Create(CreateZoneRequest request, CancellationToken ct)
    {
        var result = await commands.CreateAsync(request, ct);
        if (result.Outcome != Outcome.Ok) return this.ToErrorResult(result);
        return CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value);
    }

    [HttpPut("{id:int:min(1)}")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ZoneDto>> Update(int id, ZoneDetailsRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.UpdateAsync(id, request, ct));

    [HttpDelete("{id:int:min(1)}")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Delete(int id, CancellationToken ct) =>
        this.ToNoContentResult(await commands.DeleteAsync(id, ct));

    [HttpPost("status")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<object>> ChangeStatus(ChangeZoneStatusRequest request, CancellationToken ct) =>
        this.ToActionResult((await commands.ChangeStatusAsync(request, ct)).Map(updated => (object)new { updated }));
}
