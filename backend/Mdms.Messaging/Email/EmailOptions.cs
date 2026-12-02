using System.ComponentModel.DataAnnotations;

namespace Mdms.Messaging.Email;

// Bound from the "Email" config section. Password comes from user-secrets
//or the Email__Password env var, never appsettings.json.

public sealed class EmailOptions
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

    [Required]
    [Url]
    public string AppBaseUrl { get; set; } = string.Empty;
}