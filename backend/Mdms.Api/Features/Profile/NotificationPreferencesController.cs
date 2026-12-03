using Mdms.Api.Features.Users;
using Mdms.Contracts.Users;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Profile;

// The caller's own Email/SMS choices. The user id always comes from the token.
[ApiController]
[Produces("application/json")]
[Route("api/v1/me/notification-preferences")]
public sealed class NotificationPreferencesController(ICurrentUser user, UserCommands commands) : ControllerBase
{
    /// <summary>Saved choices, or the Enterprise defaults until the user saves.</summary>
    [HttpGet]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationPreferencesDto>> Get(CancellationToken ct)
    {
        var prefs = await commands.GetPreferencesAsync(user.UserId, ct);
        return prefs is null ? NotFound() : prefs;
    }

    [HttpPut]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<NotificationPreferencesDto>> Update(NotificationPreferencesDto request, CancellationToken ct)
    {
        var prefs = await commands.UpdatePreferencesAsync(user.UserId, request, ct);
        return prefs is null ? NotFound() : prefs;
    }
}
