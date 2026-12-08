using Mdms.Api.Common;
using Mdms.Contracts.Bills;
using Mdms.Contracts.Common;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Bills;

[ApiController]
[Produces("application/json")]
[Route("api/v1/bills")]
public sealed class BillsController(BillQueries queries, BillGenerator generator) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<BillDto>>> List([FromQuery] BillListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<BillDetailsDto>> Get(int id, CancellationToken ct)
    {
        var bill = await queries.GetAsync(id, ct);
        return bill is null ? NotFound() : bill;
    }

    /// <summary>Bills every customer for a finished month; customers already billed for it are skipped.</summary>
    [HttpPost("generate")]
    [Authorize(Policy = Policies.Enterprise)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<GenerateBillsResult>> Generate(GenerateBillsRequest request, CancellationToken ct) =>
        this.ToActionResult(await generator.GenerateAsync(request.Year, request.Month, ct));

}