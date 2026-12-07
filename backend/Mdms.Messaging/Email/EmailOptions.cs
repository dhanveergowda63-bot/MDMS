using System.ComponentModel.DataAnnotations;

namespace Mdms.Messaging.Email;

// Bound from the "Email" config section. Password comes from user-secrets
//or the Email__Password env var, never appsettings.json.

public sealed class EmailOptions : IValidatableObject
{
    public const string SectionName = "Email";

    [Required]
    public string Host { get; set; } = string.Empty;

    [Range(1, 65535)]
    public int Port { get; set; } = 587;

    public bool UseSslOnConnect { get; set; }

    [Required]
    public string Username { get; set; } = string.Empty;

    [Required]
    public string Password { get; set; } = string.Empty;

    [Required]
    [EmailAddress]
    public string FromAddress { get; set; } = string.Empty;

    [Required]
    public string FromName { get; set; } = "MDMS";

    // Default frontend for email links (the React app).
    [Required]
    [Url]
    public string AppBaseUrl { get; set; } = string.Empty;

    // Other frontends a forgot-password request may name, e.g. "csharp" -> http://localhost:5210.
    // Clients send only the key, never a URL, so nobody can get a reset link that points to their own site.
    public Dictionary<string, string> AppBaseUrls { get; set; } = new(StringComparer.OrdinalIgnoreCase);

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        foreach ((string key, string url) in AppBaseUrls)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri? uri) || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            {
                yield return new ValidationResult($"Email:AppBaseUrls:{key} must be an http(s) URL.", [nameof(AppBaseUrls)]);
            }
        }
    }

    // The base URL for a client's key; unknown or missing keys get the default.
    public string BaseUrlFor(string? app) =>
        app is not null && AppBaseUrls.TryGetValue(app, out string? url) ? url : AppBaseUrl;
}