using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.Settings;

/// <summary>
/// PUT /api/v1/zones/{zoneId}/settings (zone admin, own zone only): alert thresholds and channels.
/// 200 with the ZoneSettingsDto; 400 with field errors; 404 when it is not the caller's zone.
/// Same limits as the React form. "Low below high" and "at least one channel" are checked in the endpoint.
/// </summary>
public sealed class UpdateZoneSettingsRequest
{
    // Above 0, as in the React form.
    [Required, Range(typeof(decimal), "0.001", "1000")]
    public decimal? HighConsumptionKwh { get; set; }

    [Required, Range(typeof(decimal), "0", "1000")]
    public decimal? LowConsumptionKwh { get; set; }

    [Required, Range(1, 50)]
    public int? AbnormalReadingsPerDay { get; set; }

    // Up to 30 days.
    [Required, Range(1, 720)]
    public int? InactiveMeterHours { get; set; }

    public bool Email { get; set; }
    public bool Sms { get; set; }
    public bool InApp { get; set; }
}
