using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Users;

/// <summary>Body of PUT /api/v1/users/{id}/profile.</summary>
public sealed class UpdateProfileRequest
{
    [Required(ErrorMessage = "Name is required.")]
    [StringLength(80, MinimumLength = 2, ErrorMessage = "Enter a name of 2 to 80 characters.")]
    public string Name { get; init; } = string.Empty;

    [Required(ErrorMessage = "Email is required.")]
    [EmailAddress(ErrorMessage = "Enter a valid email address.")]
    [MaxLength(254)]
    public string Email { get; init; } = string.Empty;

    [RegularExpression(@"^(\+91[\s-]?)?[6-9]\d{9}$", ErrorMessage = "Enter a 10-digit Indian mobile number, e.g. +91 9876543210.")]
    public string? Phone { get; init; }
}
