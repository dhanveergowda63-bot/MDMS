using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Profile;

/// <summary>
/// PUT /api/v1/me: the caller edits their own name and phone.
/// Email is the login and is not changed here.
/// </summary>
public sealed class UpdateProfileRequest
{
    // Letters, spaces, dots, hyphens, apostrophes; same rule as the React form.
    [Required, MinLength(2), MaxLength(100)]
    [RegularExpression(@"^[A-Za-z .'\-]+$", ErrorMessage = "Use letters, spaces, dots, hyphens or apostrophes only.")]
    public string Name { get; set; } = "";

    // Indian mobile number, with or without +91: "+91 9876543210" or "9876543210".
    [Required, MaxLength(20)]
    [RegularExpression(@"^(\+91[\s-]?)?[6-9]\d{9}$", ErrorMessage = "Enter a 10-digit Indian mobile number, e.g. +91 9876543210.")]
    public string Phone { get; set; } = "";
}
