using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Zones;

public sealed class ZoneListQuery : PageQuery
{
    [MaxLength(100)]
    public string? Search {get; set;}
    [AllowedValues(null, "Active", "Deactivated")]
    public string? Status {get;set;}
    [AllowedValues(null, "name", "-name", "totalMeters", "-totalMeters")]
    public string? Sort {get;set;}
}