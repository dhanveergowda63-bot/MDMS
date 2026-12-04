using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Meters;

internal static class MeterCoordinates
{
    /// <summary>A point needs both values: one without the other is an error on the missing field.</summary>
    public static IEnumerable<ValidationResult> Validate(decimal? latitude, decimal? longitude)
    {
        if (latitude is not null && longitude is null)
            yield return new ValidationResult("Enter the longitude too.", ["Longitude"]);
        if (longitude is not null && latitude is null)
            yield return new ValidationResult("Enter the latitude too.", ["Latitude"]);
    }
}
