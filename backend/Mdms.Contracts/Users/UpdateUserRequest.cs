using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Users;

/// <summary>
/// PUT /api/v1/users/{id}: edit a user's details. A zone admin edits customers of their zone;
/// the enterprise edits customers and zone admins of any zone (its own account goes through PUT /me).
/// 200 with the UserDto; 400 with field errors; 404 when the caller may not edit that user;
/// 409 when the email belongs to another user. Role, zone and status do not change here.
/// </summary>
public sealed class UpdateUserRequest
{
    // Same rules as CreateCustomerRequest and the React form.
    [Required, MinLength(2), MaxLength(100)]
    [RegularExpression(@"^[A-Za-z][A-Za-z .'\-]*$", ErrorMessage = "Use letters, spaces, dots, apostrophes or hyphens only.")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, MaxLength(254)]
    public string Email { get; set; } = "";

    [Required, MaxLength(20)]
    [RegularExpression(@"^(\+91[\s-]?)?[6-9]\d{9}$", ErrorMessage = "Enter a 10-digit mobile number, e.g. +91 9876543210.")]
    public string Phone { get; set; } = "";
}
