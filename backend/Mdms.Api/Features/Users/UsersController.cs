using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;
using Mdms.Contracts.Users;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Api.Features.Users;

[ApiController]
[Produces("application/json")]
[Route("api/v1/users")]
public sealed class UsersController(UserQueries queries, UserCommands commands) : ControllerBase
{
    /// <summary>Saves name, email and phone. 409 when another account already uses the email.</summary>
    [HttpPut("{id:int:min(1)}/profile")]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> UpdateProfile(int id, UpdateProfileRequest request, CancellationToken ct)
    {
        var (result, _) = await commands.UpdateProfileAsync(id, request, ct);
        return result switch
        {
            ProfileUpdateResult.NotFound => NotFound(),
            ProfileUpdateResult.EmailTaken => Problem(
                title: "Email already in use",
                detail: "Another account already uses this email.",
                statusCode: StatusCodes.Status409Conflict),
            _ => (await queries.GetAsync(id, ct))!,
        };
    }

    [HttpGet("{id:int:min(1)}/notification-preferences")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationPreferencesDto>> GetPreferences(int id, CancellationToken ct)
    {
        var prefs = await commands.GetPreferencesAsync(id, ct);
        return prefs is null ? NotFound() : prefs;
    }

    [HttpPut("{id:int:min(1)}/notification-preferences")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationPreferencesDto>> UpdatePreferences(int id, NotificationPreferencesDto request, CancellationToken ct)
    {
        var prefs = await commands.UpdatePreferencesAsync(id, request, ct);
        return prefs is null ? NotFound() : prefs;
    }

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