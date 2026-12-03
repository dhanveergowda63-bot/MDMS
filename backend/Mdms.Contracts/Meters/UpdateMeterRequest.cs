using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Meters;

/// <summary>
/// PUT /api/v1/meters/{id}: edit a meter (zone admin: of the caller's zone; enterprise: any meter).
/// 200 with the MeterDto; 400 with field errors; 404 when the caller may not change the meter.
/// The meter number and the zone do not change; status changes go through POST /meters/status.
/// </summary>
public sealed class UpdateMeterRequest
{
    // Another active customer of the same zone (a meter never leaves its zone).
    [Required, Range(1, int.MaxValue)]
    public int? OwnerId { get; set; }

    [Required, MinLength(5), MaxLength(120)]
    public string Address { get; set; } = "";

    [Required]
    [RegularExpression("^(Domestic|Commercial|Industrial)$", ErrorMessage = "Tariff must be Domestic, Commercial or Industrial.")]
    public string TariffCategory { get; set; } = "";

    [Required]
    public DateOnly? InstalledOn { get; set; }
}
