using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Zones;

public sealed class ZoneListQuery : PageQuery
{
    [MaxLength(100)]
    public string? Search {get; set;}
    [AllowedValues(null, "Active", "Deactivated")]
    public string? Status {get;set;}
    // "field" or "-field"; an unknown field falls back to the default order.
    [RegularExpression("^-?[A-Za-z]{1,40}$", ErrorMessage = "Sort must be a field name, optionally with a leading -.")]
    public string? Sort {get;set;}
}