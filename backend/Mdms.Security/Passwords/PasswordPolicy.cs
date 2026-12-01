namespace Mdms.Security.Passwords;

/// <summary>
/// Server-side password rules. Mirrors the rules shown in the React forms
/// (web-react/src/features/auth/utils/validation.ts) and adds checks the browser cannot do.
/// </summary>
public static class PasswordPolicy
{
    public const int MinLength = 8;
    public const int MaxLength = 128;

    // Small list of the most common leaked passwords that still pass the character rules.
    private static readonly HashSet<string> Common = new(StringComparer.OrdinalIgnoreCase)
    {
        "Password1!", "Password123!", "P@ssw0rd", "P@ssw0rd1", "P@ssword1", "Passw0rd!",
        "Welcome1!", "Welcome123!", "Admin123!", "Admin@123", "Qwerty123!", "Qwerty@123",
        "Abcd1234!", "Abc@1234", "Test@123", "Test1234!", "Letmein1!", "Changeme1!",
        "Summer2026!", "Winter2026!", "Mdms@123", "Mdms1234!",
    };

    /// <summary>Returns the broken rules; an empty list means the password is acceptable.</summary>
    public static IReadOnlyList<string> Validate(string? password, string? email = null)
    {
        var errors = new List<string>();
        if (string.IsNullOrEmpty(password))
        {
            errors.Add("Password is required.");
            return errors;
        }

        if (password.Length < MinLength)
        {
            errors.Add($"Password must be at least {MinLength} characters.");
        }
        if (password.Length > MaxLength)
        {
            errors.Add($"Password must be at most {MaxLength} characters.");
        }
        if (!password.Any(char.IsAsciiLetterUpper))
        {
            errors.Add("Password needs an uppercase letter.");
        }
        if (!password.Any(char.IsAsciiLetterLower))
        {
            errors.Add("Password needs a lowercase letter.");
        }
        if (!password.Any(char.IsAsciiDigit))
        {
            errors.Add("Password needs a number.");
        }
        if (password.All(char.IsAsciiLetterOrDigit))
        {
            errors.Add("Password needs a special character.");
        }
        if (Common.Contains(password))
        {
            errors.Add("This password is too common.");
        }

        string? localPart = email?.Split('@')[0];
        if (localPart is { Length: >= 4 } && password.Contains(localPart, StringComparison.OrdinalIgnoreCase))
        {
            errors.Add("Password must not contain your email name.");
        }

        return errors;
    }
}
