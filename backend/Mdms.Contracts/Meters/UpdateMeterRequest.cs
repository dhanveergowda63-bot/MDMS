using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Meters;

/// <summary>
/// PUT /api/v1/meters/{id} (zone admin): edit a meter of the caller's zone.
/// 200 with the MeterDto; 400 with field errors; 404 when the meter is not in the caller's zone.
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
