using System.ComponentModel.DataAnnotations;
using Mdms.Api.Common;
using Mdms.Contracts.Common;
using Mdms.Contracts.Alerts;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;


namespace Mdms.Api.Features.Alerts;

[ApiController]
[Produces("application/json")]
[Route("api/v1/alerts")]
public sealed class AlertsController(AlertQueries queries, AlertCommands commands) : ControllerBase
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

    [HttpPost("{id:int:min(1)}/acknowledge")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<AlertAcknowledgementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AlertAcknowledgementDto>> Acknowledge(
        int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] AcknowledgeAlertRequest? request, CancellationToken ct) =>
        this.ToActionResult(await commands.AcknowledgeAsync(id, request, ct));

    [HttpPost("{id:int:min(1)}/resolve")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<AlertAcknowledgementDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<AlertAcknowledgementDto>> Resolve(
        int id,
        [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow), Required(ErrorMessage = "A resolution note is required.")]
        ResolveAlertRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.ResolveAsync(id, request, ct));
}
