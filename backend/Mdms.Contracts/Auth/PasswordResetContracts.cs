using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Auth;

// POST /api/v1/auth/forgot-password: always 204, whether or not the email exists.
public sealed class ForgotPasswordRequest
{
    [Required, EmailAddress, MaxLength(254)]
    public string Email { get; set; } = string.Empty;

    // Optional: which frontend the emailed link opens ("csharp" = the C# app). Leave out for the React app.
    [MaxLength(20)]
    public string? App { get; set; }
}

// POST /api/v1/auth/reset-password: 204, or 400 (link problem under "Token", weak password under "NewPassword").
public sealed class ResetPasswordRequest
{
    [Required, MaxLength(200)]
    public string Token { get; set; } = string.Empty;

    [Required, MaxLength(128)]
    public string NewPassword { get; set; } = string.Empty;
}

// GET /api/v1/auth/reset-password/{token}: "valid", "expired", "used" or "invalid".
public sealed record ResetLinkStatusResponse
{
    public string Status { get; init; } = string.Empty;
}