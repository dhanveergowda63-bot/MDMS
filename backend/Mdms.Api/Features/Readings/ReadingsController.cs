using System.Globalization;
using System.Security.Claims;
using Mdms.Contracts.Readings;
using Mdms.Security.Authorization;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Api.Features.Readings;

[ApiController]
[Produces("application/json")]
[Route("api/v1/meters/{meterId:int:min(1)}/readings")]
public sealed class ReadingsController(ReadingQueries queries) : ControllerBase
{
    [HttpGet("latest")]
    [Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin + "," + Roles.Customer)]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status403Forbidden)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<LatestReadingsDto>> GetLatest(
        int meterId, [FromQuery] LatestReadingsQuery query, CancellationToken ct)
    {
        if (User.IsInRole(Roles.ZoneAdmin) &&
            (!int.TryParse(User.FindFirstValue(SecurityClaims.ZoneId), NumberStyles.None, CultureInfo.InvariantCulture, out int zoneId)
                || zoneId <= 0))
        {
            return Forbid();
        }

        DateTimeOffset? cursor = null;
        if (query.Cursor is { } input)
        {
            if (!TryParseCursor(input, out var timestamp))
            {
                ModelState.AddModelError(nameof(query.Cursor),
                    "Cursor must be an ISO 8601 timestamp with an explicit offset and up to six fractional digits.");
                return ValidationProblem();
            }
            cursor = timestamp;
        }

        var page = await queries.GetLatestAsync(meterId, cursor, query.Limit, ct);
        return page is null ? NotFound() : Ok(page);
    }

    private static bool TryParseCursor(string input, out DateTimeOffset timestamp)
    {
        timestamp = default;
        bool zulu = input.EndsWith('Z');
        int offsetStart = input.Length - (zulu ? 1 : 6);
        if (offsetStart < 19 || input[offsetStart - 1] == '.' ||
            (!zulu && (input[offsetStart] is not ('+' or '-') || input[^3] != ':')))
        {
            return false;
        }

        return DateTimeOffset.TryParseExact(
            input, "yyyy-MM-dd'T'HH:mm:ss.FFFFFFK", CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out timestamp);
    }

    [HttpGet]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DailyReadingDto>>> GetDaily(int meterId, [FromQuery] ReadingRangeQuery query, CancellationToken ct)
    {
        if (query.To < query.From || query.To!.Value.DayNumber - query.From!.Value.DayNumber > 366)
        {
            ModelState.AddModelError("To", "Range must be from <= to and at most 366 days.");
            return ValidationProblem();
        }

        var readings = await queries.GetDailyAsync(meterId, query.From.Value, query.To.Value, ct, query.Through);
        return readings is null ? NotFound() : Ok(readings);

    }
        

    [HttpGet("hourly")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<HourlyReadingDto>>> GetHourly(int meterId, [FromQuery, BindRequired] DateOnly date,
        CancellationToken ct, [FromQuery] DateTimeOffset? through = null, [FromQuery] bool aggregate = false)
    {
        var readings = await queries.GetHourlyAsync(meterId, date, ct, through, aggregate);
        return readings is null ? NotFound() : Ok(readings);
    }
        
    
}
