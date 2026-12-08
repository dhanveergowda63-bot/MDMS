using Mdms.Api.Common;
using Mdms.Contracts.Payments;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Payments;

[ApiController]
[Produces("application/json")]
[Authorize(Policy = Policies.Customer)]
public sealed class PaymentsController(PaymentCommands commands, PaymentQueries queries) : ControllerBase
{
    /// Pay one of your own bills. 200 with Status Success or Failed; 409 if already paid.
    [HttpPost("api/v1/bills/{id:int:min(1)}/payments")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<PaymentDto>> Pay(int id, PayBillRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.PayAsync(id, request, ct));

    /// Your payment history, newest first.
    [HttpGet("api/v1/me/payments")]
    public async Task<ActionResult<List<PaymentDto>>> MyPayments(CancellationToken ct) =>
        await queries.ListMineAsync(ct);
}