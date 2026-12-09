using Mdms.Api.Common;
using Mdms.Contracts.MeterCommands;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.MeterCommands;

[ApiController]
[Produces("application/json")]
[Route("api/v1/meter-commands")]
[Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
public sealed class MeterCommandsController(BulkMeterCommandCommands commands, BulkMeterCommandQueries queries) : ControllerBase
{
    [HttpPost("bulk")]
    [RequestSizeLimit(16 * 1024)]
    [ProducesResponseType<BulkCommandSummaryDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<BulkCommandSummaryDto>> Create(CreateBulkCommandRequest request, CancellationToken ct)
    {
        var result = await commands.CreateAsync(request, ct);
        if (result.Outcome != Outcome.Ok) return this.ToErrorResult(result);
        return CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value);
    }

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<BulkCommandSummaryDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BulkCommandSummaryDto>> Get(int id, CancellationToken ct)
    {
        var summary = await queries.GetSummaryAsync(id, ct);
        return summary is null ? NotFound() : summary;
    }

    [HttpGet("{id:int:min(1)}/commands")]
    [ProducesResponseType<MeterCommandDto[]>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterCommandDto[]>> GetCommands(int id, CancellationToken ct)
    {
        var results = await queries.GetCommandsAsync(id, ct);
        return results is null ? NotFound() : results;
    }
}
