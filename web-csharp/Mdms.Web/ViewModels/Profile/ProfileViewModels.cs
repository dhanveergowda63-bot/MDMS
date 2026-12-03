using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Users;

namespace Mdms.Web.ViewModels.Profile;

// Same rules as PUT /api/v1/me (Mdms.Contracts.Profile.UpdateProfileRequest). The email is the login, so it is shown but not edited.
public sealed class ProfileForm
{
    [Required(ErrorMessage = "Name is required")]
    [StringLength(100, MinimumLength = 2, ErrorMessage = "Enter a name of 2 to 100 characters")]
    [RegularExpression(@"^[A-Za-z .'\-]+$", ErrorMessage = "Use letters, spaces, dots, hyphens or apostrophes only")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Phone is required")]
    [RegularExpression(@"^(\+91[\s-]?)?[6-9]\d{9}$", ErrorMessage = "Enter a 10-digit Indian mobile number, e.g. +91 9876543210")]
    public string Phone { get; set; } = string.Empty;
}

public sealed class SecurityForm : IValidatableObject
{
    [Required(ErrorMessage = "Current password is required")]
    [DataType(DataType.Password)]
    public string Current { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required")]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your new password")]
    [DataType(DataType.Password)]
    public string Confirm { get; set; } = string.Empty;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Password) && !Account.ResetPasswordViewModel.Rules.All(r => r.Test(Password)))
            yield return new ValidationResult("Password does not meet all the rules", [nameof(Password)]);
        else if (!string.IsNullOrEmpty(Password) && Password == Current)
            yield return new ValidationResult("New password must be different from the current one", [nameof(Password)]);
        if (!string.IsNullOrEmpty(Confirm) && Confirm != Password)
            yield return new ValidationResult("Passwords do not match", [nameof(Confirm)]);
    }
}

public sealed class NotificationsForm
{
    public bool Email { get; set; } = true;
    public bool Sms { get; set; }
}

public sealed class ProfilePageViewModel
{
    public required UserDto Account { get; init; }
    public required string Tab { get; init; }
    public ProfileForm Profile { get; init; } = new();
    public SecurityForm Security { get; init; } = new();
    public NotificationsForm Notifications { get; init; } = new();
}
