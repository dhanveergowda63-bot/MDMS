using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Meters;

/// <summary>
/// POST /api/v1/meters (zone admin): a new meter for an active customer of the caller's zone.
/// 201 with the MeterDto; 400 with field errors; 409 when the meter number is taken.
/// The zone is the owner's zone, never taken from the request.
/// </summary>
public sealed class CreateMeterRequest : IValidatableObject
{
    // "M-1234": same rule as the React form.
    [Required, MaxLength(20)]
    [RegularExpression(@"^M-\d{4,}$", ErrorMessage = "Use the format M-1234.")]
    public string MeterNumber { get; set; } = "";

    // Nullable so a missing value is caught by [Required] instead of becoming 0.
    [Required, Range(1, int.MaxValue)]
    public int? OwnerId { get; set; }

    [Required, MinLength(5), MaxLength(120)]
    public string Address { get; set; } = "";

    [Required]
    [RegularExpression("^(Domestic|Commercial|Industrial)$", ErrorMessage = "Tariff must be Domestic, Commercial or Industrial.")]
    public string TariffCategory { get; set; } = "";

    // Not in the future: checked in the endpoint (needs today's date in India time).
    [Required]
    public DateOnly? InstalledOn { get; set; }

    // Optional (CSV import and older meters have none), but both or neither.
    [Range(-90.0, 90.0)]
    public decimal? Latitude { get; set; }

    [Range(-180.0, 180.0)]
    public decimal? Longitude { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext) =>
        MeterCoordinates.Validate(Latitude, Longitude);
}
