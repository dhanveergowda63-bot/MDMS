using System.ComponentModel.DataAnnotations;

namespace Mdms.Web.Options;

/// <summary>Bound from the "ApiSettings" section. The only place the API address lives.</summary>
public sealed class ApiSettings
{
    public const string SectionName = "ApiSettings";

    [Required]
    [Url]
    public string BaseUrl { get; set; } = string.Empty;

    [Range(1, 120)]
    public int TimeoutSeconds { get; set; } = 15;
}
