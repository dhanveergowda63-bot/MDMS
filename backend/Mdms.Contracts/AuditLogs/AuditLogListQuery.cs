using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.AuditLogs;

public sealed class AuditLogListQuery : PageQuery
{
    public int? ZoneId { get; set; }
    public int? UserId { get; set; }

    [AllowedValues(null, "Success", "Failed")]
    public string? Status { get; set; }

    // Calendar days in India time, both inclusive.
    public DateOnly? From { get; set; }
    public DateOnly? To { get; set; }

    [MaxLength(100)]
    public string? Search { get; set; }

    [AllowedValues(null, "-loggedAt", "loggedAt")]
    public string? Sort { get; set; }
}
