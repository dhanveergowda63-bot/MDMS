using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Alerts;

public sealed class AlertListQuery : PageQuery
{
    public int? ZoneId{get;set;}
    [AllowedValues(null, "Critical", "Warning", "Info")]
    public string? Severity {get;set;}
    public bool? Unresolved {get;set;}
    
    [MaxLength(100)]
    public string? Search {get;set;}
    [AllowedValues(null, "-createdAt", "createdAt")]
    public string? Sort {get;set;}
    [AllowedValues(null, "Open", "Acknowledged", "Resolved")]
    public string? Status {get;set;}
}