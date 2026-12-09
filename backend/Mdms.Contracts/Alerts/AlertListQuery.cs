using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Alerts;

public sealed class AlertListQuery : PageQuery
{
    public int? ZoneId{get;set;}
    [Range(1, int.MaxValue)]
    public int? MeterId { get; set; }
    [AllowedValues(null, "Critical", "Warning", "Info")]
    public string? Severity {get;set;}
    public bool? Unresolved {get;set;}
    
    [MaxLength(100)]
    public string? Search {get;set;}
    // "field" or "-field"; an unknown field falls back to the default order.
    [RegularExpression("^-?[A-Za-z]{1,40}$", ErrorMessage = "Sort must be a field name, optionally with a leading -.")]
    public string? Sort {get;set;}
    [AllowedValues(null, "Open", "Acknowledged", "Resolved")]
    public string? Status {get;set;}
    [MaxLength(100)]
    public string? Type { get; set; }
}
