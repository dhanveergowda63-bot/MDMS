using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Alerts;

public sealed record AcknowledgeAlertRequest
{
    [StringLength(500, ErrorMessage = "The acknowledgement note must be at most 500 characters.")]
    public string? Note
    {
        get => field;
        init => field = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
    }
}
