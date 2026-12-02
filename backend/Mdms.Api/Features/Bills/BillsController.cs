using Mdms.Contracts.Bills;
using Mdms.Contracts.Common;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Bills;

[ApiController]
[Produces("application/json")]
[Route("api/v1/bills")]
public sealed class BillsController(BillQueries queries) : ControllerBase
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

}