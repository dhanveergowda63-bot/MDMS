using Mdms.Contracts.Auth;
using Mdms.Messaging.PasswordReset;
using Mdms.Security.Http;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace Mdms.Api.Features.Auth;

// Forgot and reset password. Open to signed-out users, rate-limited like login.
[ApiController]
[Produces("application/json")]
[Route("api/v1/auth")]
[AllowAnonymous]
[EnableRateLimiting(RateLimitPolicies.Auth)]
public sealed class PasswordResetController : ControllerBase
{
    // Null when this API runs without Email settings (see Program.cs).
    private PasswordResetService? Resets => HttpContext.RequestServices.GetService<PasswordResetService>();

    /// <summary>Emails a reset link if the account exists. Same answer either way.</summary>
    [HttpPost("forgot-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> Forgot(ForgotPasswordRequest request, CancellationToken ct)
    {
        if (Resets is not { } resets) return EmailNotConfigured();
        await resets.RequestResetAsync(request.Email, request.App, ct);
        return NoContent();
    }

    /// <summary>Checks a link when the reset page opens.</summary>
    [HttpGet("reset-password/{token}")]
    public async Task<ActionResult<ResetLinkStatusResponse>> Check(string token, CancellationToken ct)
    {
        if (Resets is not { } resets) return EmailNotConfigured();
        ResetLinkStatus status = await resets.CheckLinkAsync(token, ct);
        return new ResetLinkStatusResponse { Status = Name(status) };
    }

    /// <summary>Saves the new password if the link is still valid.</summary>
    [HttpPost("reset-password")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Reset(ResetPasswordRequest request, CancellationToken ct)
    {
        if (Resets is not { } resets) return EmailNotConfigured();
        ResetPasswordResult result = await resets.ResetPasswordAsync(request.Token, request.NewPassword, ct);
        if (result.Succeeded) return NoContent();

        if (result.LinkStatus != ResetLinkStatus.Valid)
        {
            ModelState.AddModelError(nameof(request.Token), LinkMessage(result.LinkStatus));
            var problem = new ValidationProblemDetails(ModelState) { Status = 400, Title = "The reset link cannot be used." };
            problem.Extensions["linkStatus"] = Name(result.LinkStatus); // React reads this
            return BadRequest(problem);
        }

        foreach (string error in result.PasswordErrors) ModelState.AddModelError(nameof(request.NewPassword), error);
        return ValidationProblem(ModelState);
    }

    private static string Name(ResetLinkStatus s) => s.ToString().ToLowerInvariant();

    private static string LinkMessage(ResetLinkStatus s) => s switch
    {
        ResetLinkStatus.Expired => "This reset link has expired. Please request a new one.",
        ResetLinkStatus.Used => "This reset link has already been used. Please request a new one.",
        _ => "This reset link is not valid. Please request a new one.",
    };

    private ObjectResult EmailNotConfigured() =>
        Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "Password reset email is not set up on this API.");
}