using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Zones;

/// <summary>
/// PUT /api/v1/zones/{id} (enterprise): the editable details of a zone.
/// 200 with the ZoneDto; 400 with field errors; 404 when the zone does not exist; 409 when the name is taken.
/// </summary>
public class ZoneDetailsRequest
{
    // Same rules as the React form.
    [Required, MinLength(3), MaxLength(100)]
    public string Name { get; set; } = "";

    [Required, MaxLength(200)]
    public string Location { get; set; } = "";

    [Required]
    [RegularExpression(@"^[0-9]{6}$", ErrorMessage = "Pincode must be 6 digits.")]
    public string Pincode { get; set; } = "";

    [Required, MaxLength(200)]
    public string Description { get; set; } = "";

    // Nullable so a missing value is an error instead of 0 (a point in the ocean on the map).
    [Required, Range(-90.0, 90.0)]
    public decimal? Latitude { get; set; }

    [Required, Range(-180.0, 180.0)]
    public decimal? Longitude { get; set; }
}
