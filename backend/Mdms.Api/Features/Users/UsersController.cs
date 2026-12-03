using System.ComponentModel.DataAnnotations;
using Mdms.Api.Common;
using Mdms.Contracts.Common;
using Mdms.Contracts.Users;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Api.Features.Users;

[ApiController]
[Produces("application/json")]
[Route("api/v1/users")]
public sealed class UsersController(UserQueries queries, UserManagementCommands commands) : ControllerBase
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

    [HttpPost]
    [Authorize(Policy = Policies.ZoneAdmin)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create(CreateCustomerRequest request, CancellationToken ct)
    {
        var result = await commands.CreateCustomerAsync(request, ct);
        if (result.Outcome != Outcome.Ok) return this.ToErrorResult(result);
        return CreatedAtAction(nameof(Get), new { id = result.Value!.Id }, result.Value);
    }

    [HttpPut("{id:int:min(1)}")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Update(int id, UpdateUserRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.UpdateAsync(id, request, ct));

    [HttpPost("status")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<object>> ChangeStatus(ChangeCustomerStatusRequest request, CancellationToken ct) =>
        this.ToActionResult((await commands.ChangeStatusAsync(request, ct)).Map(updated => (object)new { updated }));
}
