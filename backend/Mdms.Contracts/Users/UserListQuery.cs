using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Users;

public sealed class UserListQuery : PageQuery
{
    public int? ZoneId {get;set;}
    [AllowedValues(null, "enterprise", "zone_admin", "customer")]
    public string? Role {get;set;}

    [MaxLength(100)]
    public string? Search {get; set;}

    [AllowedValues(null, "Active", "Deactivated")]
    public string? Status { get; set; }

    [AllowedValues(null, "name", "-createdAt")]
    public string? Sort {get;set;}
}