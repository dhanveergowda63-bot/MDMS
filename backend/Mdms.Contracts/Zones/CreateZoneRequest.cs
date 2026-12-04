using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Zones;

/// <summary>
/// POST /api/v1/zones (enterprise): a new zone together with its zone admin account.
/// 201 with the ZoneDto; 400 with field errors; 409 when the zone name or the admin email is taken.
/// The admin gets no usable password here: they set one through the "set your password" email.
/// </summary>
public sealed class CreateZoneRequest : ZoneDetailsRequest
{
    [Required, MinLength(2), MaxLength(100)]
    [RegularExpression(@"^[A-Za-z][A-Za-z .'\-]*$", ErrorMessage = "Use letters, spaces, dots, apostrophes or hyphens only.")]
    public string AdminName { get; set; } = "";

    [Required, EmailAddress, MaxLength(254)]
    public string AdminEmail { get; set; } = "";

    [Required, MaxLength(20)]
    [RegularExpression(@"^(\+91[\s-]?)?[6-9]\d{9}$", ErrorMessage = "Enter a 10-digit mobile number, e.g. +91 9876543210.")]
    public string AdminPhone { get; set; } = "";
}
