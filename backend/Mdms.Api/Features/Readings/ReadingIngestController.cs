using Mdms.Contracts.Readings;
using Mdms.Security.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Mdms.Api.Features.Readings;

[ApiController]
[Produces("application/json")]
[Route("api/v1/readings")]
[Authorize(AuthenticationSchemes = SimulatorApiKeyHandler.SchemeName)]
public sealed class ReadingIngestController(ReadingCommands commands, SimulatorMeterQueries meters) : ControllerBase
{
    [HttpGet("simulator/meters")]
    [ProducesResponseType<SimulatorMetersPage>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public Task<SimulatorMetersPage> GetSimulatorMeters([FromQuery] SimulatorMetersQuery query, CancellationToken ct) =>
        meters.GetAsync(query, ct);

    [HttpPost("ingest")]
    [RequestSizeLimit(128 * 1024)]
    [IngestRequestSizeExceptionFilter]
    [ProducesResponseType<IngestReadingsResult>(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
    public Task<IngestReadingsResult> Ingest(IngestReadingsRequest request, CancellationToken ct) =>
        commands.IngestAsync(request, ct);
}

internal sealed class IngestRequestSizeExceptionFilterAttribute : ExceptionFilterAttribute
{
    public override void OnException(ExceptionContext context)
    {
        // Kestrel can enforce the size limit while MVC is reading the request body.
        if (context.Exception is BadHttpRequestException { StatusCode: StatusCodes.Status413PayloadTooLarge })
        {
            context.Result = new StatusCodeResult(StatusCodes.Status413PayloadTooLarge);
            context.ExceptionHandled = true;
        }
    }
}
