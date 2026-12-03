using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Meters;

public sealed class MeterListQuery : PageQuery
{
    public int? ZoneId { get; set; }      // Zone Admin pages: only this zone
    public int? OwnerId { get; set; }     // customer details: their meters

    [AllowedValues(null, "Active", "Pending", "Deactivated")]
    public string? Status { get; set; }

    [AllowedValues(null, "Domestic", "Commercial", "Industrial")]
    public string? TariffCategory {get;set;}

    [MaxLength(100)]
    public string? Search {get;set;}

    // "field" or "-field"; an unknown field falls back to the default order.
    [RegularExpression("^-?[A-Za-z]{1,40}$", ErrorMessage = "Sort must be a field name, optionally with a leading -.")]
    public string? Sort {get;set;}
}