using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;
using Mdms.Contracts.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Api.Features.Users;

[ApiController]
[Produces("application/json")]
[Route("api/v1/users")]
public sealed class UsersController(UserQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> List([FromQuery] UserListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> Get(int id, CancellationToken ct)
    {
        var user = await queries.GetAsync(id, ct);
        return user is null ? NotFound() : user;
    }

    [HttpGet("stats")]
    public async Task<ActionResult<UserStatsDto>> GetStats([FromQuery, BindRequired, Range(2000, 2100)] int year, CancellationToken ct) =>
        await queries.StatsAsync(year, ct);
}