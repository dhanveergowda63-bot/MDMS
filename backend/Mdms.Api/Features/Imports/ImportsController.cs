using Mdms.Contracts.Imports;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Imports;

/// <summary>
/// CSV import for the zone admin, into their own zone (from the token). Send the file as
/// multipart/form-data in a field named "file". Preview saves nothing; the commit saves every row
/// in one transaction or none (422 with the same body as the preview when any row has an error).
/// </summary>
[ApiController]
[Produces("application/json")]
[Route("api/v1/imports")]
[Authorize(Policy = Policies.ZoneAdmin)]
[RequestSizeLimit(ImportCommands.MaxBytes + 64 * 1024)] // the file plus the multipart framing
public sealed class ImportsController(ImportCommands commands) : ControllerBase
{
    [HttpPost("customers/preview")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportPreviewDto>> PreviewCustomers(IFormFile file, CancellationToken ct) =>
        await ReadAsync(file, ct) is { } text ? await commands.PreviewCustomersAsync(text, ct) : FileProblem();

    [HttpPost("customers")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ImportPreviewDto>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ImportResultDto>> ImportCustomers(IFormFile file, CancellationToken ct) =>
        await ReadAsync(file, ct) is { } text ? Outcome(await commands.CommitCustomersAsync(text, ct)) : FileProblem();

    [HttpPost("meters/preview")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<ImportPreviewDto>> PreviewMeters(IFormFile file, CancellationToken ct) =>
        await ReadAsync(file, ct) is { } text ? await commands.PreviewMetersAsync(text, ct) : FileProblem();

    [HttpPost("meters")]
    [Consumes("multipart/form-data")]
    [ProducesResponseType<ImportPreviewDto>(StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<ImportResultDto>> ImportMeters(IFormFile file, CancellationToken ct) =>
        await ReadAsync(file, ct) is { } text ? Outcome(await commands.CommitMetersAsync(text, ct)) : FileProblem();

    private static async Task<string?> ReadAsync(IFormFile? file, CancellationToken ct) =>
        file is null || file.Length == 0 || file.Length > ImportCommands.MaxBytes ? null : await ImportCommands.ReadTextAsync(file, ct);

    private ActionResult FileProblem()
    {
        ModelState.AddModelError("file", "Upload a CSV file of at most 1 MB.");
        return ValidationProblem(ModelState);
    }

    private ActionResult<ImportResultDto> Outcome(ImportCommands.CommitOutcome outcome) =>
        outcome switch
        {
            { Result: { } result } => result,
            { Preview: { } preview } => UnprocessableEntity(preview),
            _ => Problem(title: outcome.Conflict, statusCode: StatusCodes.Status409Conflict),
        };
}
