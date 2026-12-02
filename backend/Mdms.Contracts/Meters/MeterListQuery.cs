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

    [AllowedValues(null, "meterNumber", "-lastReadingAt", "status")]
    public string? Sort {get;set;}
}