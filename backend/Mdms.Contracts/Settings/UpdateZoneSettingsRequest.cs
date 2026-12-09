using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Settings;

/// <summary>Body of PUT /api/v1/zones/{zoneId}/settings.</summary>
public sealed class UpdateZoneSettingsRequest : IValidatableObject
{
    [Range(typeof(decimal), "0.5", "10000", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Enter a value between 0.5 and 10,000 kWh.")]
    public decimal HighConsumptionKwh { get; init; }

    [Range(typeof(decimal), "0", "10000", ParseLimitsInInvariantCulture = true,
        ErrorMessage = "Enter a value between 0 and 10,000 kWh.")]
    public decimal LowConsumptionKwh { get; init; }

    [Range(1, 100, ErrorMessage = "Enter a whole number between 1 and 100.")]
    public int AbnormalReadingsPerDay { get; init; }

    [Range(1, 720, ErrorMessage = "Enter a whole number of hours between 1 and 720.")]
    public int InactiveMeterHours { get; init; }

    public bool Email { get; init; }
    public bool Sms { get; init; }
    public bool InApp { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // The database has the same rule (ck_zone_settings_thresholds).
        if (LowConsumptionKwh >= HighConsumptionKwh)
            yield return new ValidationResult("Must be lower than the high consumption threshold.", [nameof(LowConsumptionKwh)]);
        if (!Email && !Sms && !InApp)
            yield return new ValidationResult("Choose at least one channel.", [nameof(InApp)]);
    }
}
