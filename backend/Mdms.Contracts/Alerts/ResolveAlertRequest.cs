using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Alerts;

public sealed record ResolveAlertRequest
{
    [Required(ErrorMessage = "A resolution note is required.")]
    [StringLength(500, ErrorMessage = "The resolution note must be at most 500 characters.")]
    public string? Note
    {
        get => field;
        init => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
