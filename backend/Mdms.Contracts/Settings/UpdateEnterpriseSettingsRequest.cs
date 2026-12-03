using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Settings;

/// <summary>Body of PUT /api/v1/enterprise-settings. Flat, so every field is validated.</summary>
public sealed class UpdateEnterpriseSettingsRequest : IValidatableObject
{
    [Range(1, 120, ErrorMessage = "Enter a number of months between 1 and 120.")]
    public int MeterReadingsMonths { get; init; }

    [Range(1, 120, ErrorMessage = "Enter a number of months between 1 and 120.")]
    public int AlertsMonths { get; init; }

    [Range(5, 240, ErrorMessage = "Enter a number of minutes between 5 and 240.")]
    public int AutoLogoutMinutes { get; init; }

    [Range(30, 3650, ErrorMessage = "Enter a number of days between 30 and 3,650.")]
    public int AuditLogRetentionDays { get; init; }

    [Required, MaxLength(64)]
    public string TimeZone { get; init; } = string.Empty;

    [Required, MaxLength(8)]
    public string DefaultLanguage { get; init; } = string.Empty;

    [Required, StringLength(3, MinimumLength = 3, ErrorMessage = "Use a 3-letter currency code, e.g. INR.")]
    public string Currency { get; init; } = string.Empty;

    public bool Email { get; init; }
    public bool Sms { get; init; }
    public bool InApp { get; init; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Email && !Sms && !InApp)
            yield return new ValidationResult("Choose at least one default channel.", [nameof(InApp)]);
        if (!TimeZoneInfo.TryFindSystemTimeZoneById(TimeZone, out _))
            yield return new ValidationResult("Unknown time zone.", [nameof(TimeZone)]);
    }

    public EnterpriseSettingsDto ToDto() => new()
    {
        DataRetention = new DataRetentionDto { MeterReadingsMonths = MeterReadingsMonths, AlertsMonths = AlertsMonths },
        Policies = new PoliciesDto { AutoLogoutMinutes = AutoLogoutMinutes, AuditLogRetentionDays = AuditLogRetentionDays },
        Localisation = new LocalisationDto { TimeZone = TimeZone, DefaultLanguage = DefaultLanguage, Currency = Currency.ToUpperInvariant() },
        NotificationDefaults = new ChannelsDto { Email = Email, Sms = Sms, InApp = InApp },
    };
}
