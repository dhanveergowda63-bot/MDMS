using Mdms.Api.Common;
using Mdms.Contracts.Auth;
using Mdms.Security.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Mdms.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(LoginCommands commands, RefreshTokenCommands refreshTokens) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.LoginAsync(request, ct));

    // Anonymous: by the time the client refreshes, its access token has usually expired.
    [HttpPost("refresh")]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Refresh(RefreshRequest request, CancellationToken ct) =>
        this.ToActionResult(await refreshTokens.RotateAsync(request.RefreshToken, ct));

    // Anonymous for the same reason as refresh: the access token may already have expired.
    [HttpPost("logout")]
    [AllowAnonymous]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Logout(RefreshRequest request, CancellationToken ct) =>
        this.ToNoContentResult(await refreshTokens.LogoutAsync(request.RefreshToken, ct));
}