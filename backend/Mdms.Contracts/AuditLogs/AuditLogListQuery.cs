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

    // "field" or "-field"; an unknown field falls back to the default order.
    [RegularExpression("^-?[A-Za-z]{1,40}$", ErrorMessage = "Sort must be a field name, optionally with a leading -.")]
    public string? Sort { get; set; }
}
