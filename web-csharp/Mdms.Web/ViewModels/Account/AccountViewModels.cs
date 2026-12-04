using System.ComponentModel.DataAnnotations;

namespace Mdms.Web.ViewModels.Account;

public sealed class LoginViewModel
{
    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Enter a valid email address")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Password is required")]
    [MaxLength(128)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    public string? ReturnUrl { get; set; }
    public bool RememberMe { get; set; }
}

public sealed class ForgotPasswordViewModel
{
    [Required(ErrorMessage = "Email is required")]
    [EmailAddress(ErrorMessage = "Enter a valid email address")]
    public string Email { get; set; } = string.Empty;
}

public sealed class ResetPasswordViewModel : IValidatableObject
{
    public string Token { get; set; } = string.Empty;

    [Required(ErrorMessage = "New password is required")]
    [MaxLength(128)]
    [DataType(DataType.Password)]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Please confirm your password")]
    [DataType(DataType.Password)]
    public string Confirm { get; set; } = string.Empty;

    /// <summary>The same rules as the React app and Mdms.Security's PasswordPolicy.</summary>
    public static readonly (string Label, Func<string, bool> Test)[] Rules =
    [
        ("At least 8 characters", p => p.Length >= 8),
        ("One uppercase letter", p => p.Any(char.IsAsciiLetterUpper)),
        ("One lowercase letter", p => p.Any(char.IsAsciiLetterLower)),
        ("One number", p => p.Any(char.IsAsciiDigit)),
        ("One special character", p => p.Any(c => !char.IsAsciiLetterOrDigit(c))),
    ];

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!string.IsNullOrEmpty(Password) && !Rules.All(r => r.Test(Password)))
            yield return new ValidationResult("Password does not meet all the rules below", [nameof(Password)]);
        if (!string.IsNullOrEmpty(Confirm) && Confirm != Password)
            yield return new ValidationResult("Passwords do not match", [nameof(Confirm)]);
    }
}
