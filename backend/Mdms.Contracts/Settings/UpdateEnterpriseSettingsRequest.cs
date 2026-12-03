using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Settings;

/// <summary>
/// PUT /api/v1/enterprise-settings (enterprise only): the organisation-wide settings.
/// 200 with the EnterpriseSettingsDto; 400 with field errors.
/// Same limits as the React form. "Known time zone" and "at least one channel" are checked in the endpoint.
/// </summary>
public sealed class UpdateEnterpriseSettingsRequest
{
    [Required, Range(1, 120)]
    public int? MeterReadingsMonths { get; set; }

    [Required, Range(1, 120)]
    public int? AlertsMonths { get; set; }

    [Required, Range(5, 480)]
    public int? AutoLogoutMinutes { get; set; }

    [Required, Range(30, 3650)]
    public int? AuditLogRetentionDays { get; set; }

    // IANA id, e.g. "Asia/Kolkata".
    [Required, MaxLength(64)]
    public string TimeZone { get; set; } = "";

    // ISO 639-1, e.g. "en".
    [Required, RegularExpression("^[a-z]{2}$", ErrorMessage = "Use a two-letter language code, e.g. en.")]
    public string DefaultLanguage { get; set; } = "";

    // ISO 4217, e.g. "INR".
    [Required, RegularExpression("^[A-Z]{3}$", ErrorMessage = "Use a three-letter currency code, e.g. INR.")]
    public string Currency { get; set; } = "";

    public bool Email { get; set; }
    public bool Sms { get; set; }
    public bool InApp { get; set; }
}
