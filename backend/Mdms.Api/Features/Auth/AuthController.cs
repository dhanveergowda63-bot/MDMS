using Mdms.Api.Common;
using Mdms.Contracts.Auth;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(LoginCommands commands) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct) =>
        this.ToActionResult(await commands.LoginAsync(request, ct));
}
