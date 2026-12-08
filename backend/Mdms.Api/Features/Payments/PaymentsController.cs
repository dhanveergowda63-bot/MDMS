using Mdms.Api.Common;
using Mdms.Contracts.Payments;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Payments;

[ApiController]
[Produces("application/json")]
[Authorize(Policy = Policies.Customer)]
public sealed class PaymentsController(PaymentCommands commands, PaymentQueries queries, IOptionsMonitor<PaymentGatewayOptions> gatewayOptions) : ControllerBase
{
    /// Pay one of your own bills. 200 with Status Success or Failed; 409 if already paid.
    [HttpPost("api/v1/bills/{id:int:min(1)}/payments")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<PaymentDto>> Pay(int id, PayBillRequest request, CancellationToken ct)
    {
        if (request.TestOutcome is not null && !gatewayOptions.CurrentValue.AllowTestOutcome)
        {
            ModelState.AddModelError(nameof(request.TestOutcome), "A test outcome is only allowed in the demo setup.");
            return ValidationProblem(ModelState);
        }
        return this.ToActionResult(await commands.PayAsync(id, request, ct));
    }
    
    /// Your payment history, newest first.
    [HttpGet("api/v1/me/payments")]
    public async Task<ActionResult<List<PaymentDto>>> MyPayments(CancellationToken ct) =>
        await queries.ListMineAsync(ct);
}