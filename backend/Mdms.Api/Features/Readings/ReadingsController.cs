using Mdms.Contracts.Readings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Api.Features.Readings;

[ApiController]
[Produces("application/json")]
[Route("api/v1/meters/{meterId:int:min(1)}/readings")]
public sealed class ReadingsController(ReadingQueries queries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<DailyReadingDto>>> GetDaily(int meterId, [FromQuery] ReadingRangeQuery query, CancellationToken ct)
    {
        if (query.To < query.From || query.To!.Value.DayNumber - query.From!.Value.DayNumber > 366)
        {
            ModelState.AddModelError("To", "Range must be from <= to and at most 366 days.");
            return ValidationProblem();
        }

        var readings = await queries.GetDailyAsync(meterId, query.From.Value, query.To.Value, ct);
        return readings is null ? NotFound() : Ok(readings);

    }
        

    [HttpGet("hourly")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<HourlyReadingDto>> GetHourly(int meterId, [FromQuery, BindRequired] DateOnly date, CancellationToken ct)
    {
        var readings = await queries.GetHourlyAsync(meterId, date, ct);
        return readings is null ? NotFound() : Ok(readings);
    }
        
    
}