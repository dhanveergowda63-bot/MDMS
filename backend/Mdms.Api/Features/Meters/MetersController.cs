using Mdms.Api.Common;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Meters;

[ApiController]
[Produces("application/json")]
[Route("api/v1/meters")]
public sealed class MetersController(MeterQueries queries, MeterCommands commands) : ControllerBase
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

    [HttpPost]
    [Authorize(Policy = Policies.ZoneAdmin)]
    [ProducesResponseType<MeterDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterDto>> Create(CreateMeterRequest request, CancellationToken ct)
    {
        var result = await commands.CreateAsync(request, ct);
        if (result.Outcome != Outcome.Ok) return this.ToErrorResult(result);
        return CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value);
    }

    [HttpPost("status")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> ChangeStatus(ChangeMeterStatusRequest request, CancellationToken ct) =>
        this.ToActionResult((await commands.ChangeStatusAsync(request, ct)).Map(updated => (object)new { updated }));

    [HttpPut("{id:int:min(1)}")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterDto>> Update(int id, UpdateMeterRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.UpdateAsync(id, request, ct));
}
