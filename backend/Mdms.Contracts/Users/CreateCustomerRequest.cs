using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Users;

/// <summary>
/// POST /api/v1/users (zone admin): a new customer in the caller's zone.
/// 201 with the UserDto; 400 with field errors; 409 when the email is taken.
/// The customer gets no usable password here: they set one through the "set your password" email.
/// </summary>
public sealed class CreateCustomerRequest
{
    // Same rules as the React form.
    [Required, MinLength(2), MaxLength(100)]
    [RegularExpression(@"^[A-Za-z][A-Za-z .'\-]*$", ErrorMessage = "Use letters, spaces, dots, apostrophes or hyphens only.")]
    public string Name { get; set; } = "";

    [Required, EmailAddress, MaxLength(254)]
    public string Email { get; set; } = "";

    [Required, MaxLength(20)]
    [RegularExpression(@"^(\+91[\s-]?)?[6-9]\d{9}$", ErrorMessage = "Enter a 10-digit mobile number, e.g. +91 9876543210.")]
    public string Phone { get; set; } = "";
}
