using Mdms.Api.Common;
using Mdms.Api.Features.Users;
using Mdms.Contracts.Profile;
using Mdms.Contracts.Users;
using Mdms.Security.CurrentUser;
using Mdms.Security.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Mdms.Api.Features.Profile;

// The caller's own account. The user id always comes from the token.
[ApiController]
[Produces("application/json")]
[Route("api/v1/me")]
public sealed class ProfileController(ICurrentUser user, UserQueries users, ProfileCommands commands) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserDto>> Get(CancellationToken ct)
    {
        var profile = await users.GetAsync(user.UserId, ct);
        return profile is null ? NotFound() : profile;
    }

    [HttpPut]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserDto>> Update(UpdateProfileRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.UpdateAsync(user.UserId, request, ct));

    [HttpPut("password")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct) =>
        this.ToNoContentResult(await commands.ChangePasswordAsync(user.UserId, request, ct));
}
