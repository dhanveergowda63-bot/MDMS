using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Profile;

/// <summary>
/// PUT /api/v1/me/password: 204 on success; 400 with field errors when the current
/// password is wrong or the new one breaks the password rules.
/// </summary>
public sealed class ChangePasswordRequest
{
    [Required, MaxLength(128)]
    public string CurrentPassword { get; set; } = "";

    // The full rules are checked by PasswordPolicy in the endpoint.
    [Required, MaxLength(128)]
    public string NewPassword { get; set; } = "";
}
