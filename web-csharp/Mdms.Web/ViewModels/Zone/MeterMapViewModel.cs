using Mdms.Contracts.Dashboards;
using Mdms.Contracts.Meters;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.ViewModels.Zone;

public sealed record MeterMapViewModel(IReadOnlyList<MeterMapMarker> Markers, IReadOnlyList<UnmappedMeter> Unmapped,
    bool AlertsAvailable)
{
    public static MeterMapViewModel Create(int zoneId, IReadOnlyList<MeterDto> meters, IReadOnlyList<ZoneMeterAlertDto>? alerts)
    {
        var markers = new List<MeterMapMarker>();
        var unmapped = new List<UnmappedMeter>();
        var byMeter = alerts?.ToDictionary(a => a.MeterId);

        foreach (var meter in meters.Where(m => m.ZoneId == zoneId).DistinctBy(m => m.Id))
        {
            var detailsUrl = $"/zone/meters/{meter.Id}";
            var criticalAlertsUrl = AlertLinks.ZoneCritical(meter.Id);
            var meterAlerts = byMeter?.GetValueOrDefault(meter.Id);
            int? openCritical = byMeter is null ? null : meterAlerts?.OpenCritical ?? 0;
            int? acknowledgedCritical = byMeter is null ? null : meterAlerts?.AcknowledgedCritical ?? 0;
            int? warnings = byMeter is null ? null : meterAlerts?.Warnings ?? 0;
            var latest = meterAlerts?.LatestAlert;
            if (meter.Latitude is not (>= -90 and <= 90) || meter.Longitude is not (>= -180 and <= 180))
            {
                unmapped.Add(new(meter.Id, meter.MeterNumber, meter.OwnerName, $"{detailsUrl}/edit",
                    openCritical + acknowledgedCritical, criticalAlertsUrl));
                continue;
            }
            string status = meter.Status switch
            {
                "Deactivated" => "Deactivated",
                _ when openCritical > 0 || acknowledgedCritical > 0 => "Critical",
                _ when warnings > 0 => "Warning",
                "Pending" => "Pending",
                "Active" when byMeter is not null => "Healthy",
                _ => "Unknown"
            };

            markers.Add(new(meter.Id, meter.MeterNumber, meter.Latitude.Value, meter.Longitude.Value, status,
                meter.OwnerName, meter.Address, meter.ZoneName, meter.TariffCategory, meter.Status,
                Format.Date(meter.InstalledOn), meter.LastReadingKwh is { } reading ? Format.Kwh(reading, 2) : "No readings yet",
                meter.LastReadingAt is { } readingAt ? Format.DateTime(readingAt) : null, openCritical, acknowledgedCritical,
                warnings, AlertPreview(latest), detailsUrl, criticalAlertsUrl));
        }
        return new(markers, unmapped, alerts is not null);
    }

    public static MeterMapAlert? AlertPreview(LatestMeterAlertDto? alert) =>
        alert is null ? null : new(string.IsNullOrWhiteSpace(alert.Message) ? alert.Type : alert.Message,
            alert.Severity, alert.Status, Format.DateTime(alert.CreatedAt));
}

public sealed record MeterMapMarker(int Id, string MeterNumber, decimal Latitude, decimal Longitude, string MapStatus,
    string Owner, string Address, string Zone, string Tariff, string MeterStatus, string InstalledOn, string LastReading,
    string? LastReadingAt, int? OpenCritical, int? AcknowledgedCritical, int? Warnings, MeterMapAlert? LatestAlert,
    string DetailsUrl, string CriticalAlertsUrl);

public sealed record MeterMapAlert(string Message, string Severity, string Status, string CreatedAt);

public sealed record UnmappedMeter(int Id, string MeterNumber, string Owner, string DetailsUrl, int? UnresolvedCriticalAlerts,
    string CriticalAlertsUrl);
