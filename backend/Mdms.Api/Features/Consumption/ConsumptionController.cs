using Mdms.Contracts.Consumption;
using Mdms.Contracts.Readings;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;


namespace Mdms.Api.Features.Consumption;

[ApiController]
[Produces("application/json")]
[Route("api/v1/zones/{zoneId:int:min(1)}/consumption")]
public sealed class ConsumptionController(ConsumptionQueries queries) : ControllerBase
{
    [HttpGet]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ZoneDailyConsumptionDto>>> GetZoneDaily(
        int zoneId, [FromQuery] ReadingRangeQuery query, CancellationToken ct)
    {
        if (query.To < query.From || query.To!.Value.DayNumber - query.From!.Value.DayNumber > 366)
        {
            ModelState.AddModelError("To", "Range must be from <= to and at most 366 days.");
            return ValidationProblem();
        }

        var days = await queries.GetZoneDailyAsync(zoneId, query.From.Value, query.To.Value, ct);
        return days is null ? NotFound() : Ok(days);
    }

    [HttpGet("hourly")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<IReadOnlyList<ZoneHourlyConsumptionDto>>> GetZoneHourly(
        int zoneId, [FromQuery, BindRequired] DateOnly date, CancellationToken ct)
    {
        var hours = await queries.GetZoneHourlyAsync(zoneId, date, ct);
        return hours is null ? NotFound() : Ok(hours);
    }
        
    
}