using Mdms.Contracts.Alerts;
using Mdms.Contracts.Meters;
using Mdms.Web.Ui;

namespace Mdms.Web.ViewModels.Zone;

public sealed record MeterMapViewModel(IReadOnlyList<MeterMapMarker> Markers, IReadOnlyList<UnmappedMeter> Unmapped,
    bool AlertsAvailable)
{
    public static MeterMapViewModel Create(int zoneId, IReadOnlyList<MeterDto> meters, IReadOnlyList<AlertDto>? alerts)
    {
        var markers = new List<MeterMapMarker>();
        var unmapped = new List<UnmappedMeter>();
        var byMeter = alerts?.Where(a => a.ZoneId == zoneId && a.Status is "Open" or "Acknowledged")
            .DistinctBy(a => a.Id).ToLookup(a => a.MeterId);

        foreach (var meter in meters.Where(m => m.ZoneId == zoneId).DistinctBy(m => m.Id))
        {
            var detailsUrl = $"/zone/meters/{meter.Id}";
            if (meter.Latitude is not (>= -90 and <= 90) || meter.Longitude is not (>= -180 and <= 180))
            {
                unmapped.Add(new(meter.MeterNumber, meter.OwnerName, $"{detailsUrl}/edit"));
                continue;
            }

            var unresolved = byMeter?[meter.Id].ToList();
            var latest = unresolved?.MaxBy(a => a.CreatedAt);
            int? openCritical = unresolved?.Count(a => a.Severity == "Critical" && a.Status == "Open");
            int? acknowledgedCritical = unresolved?.Count(a => a.Severity == "Critical" && a.Status == "Acknowledged");
            int? warnings = unresolved?.Count(a => a.Severity == "Warning");
            string status = meter.Status switch
            {
                "Deactivated" => "Deactivated",
                _ when openCritical > 0 || acknowledgedCritical > 0 => "Critical",
                _ when warnings > 0 => "Warning",
                "Pending" => "Pending",
                "Active" when unresolved is not null => "Healthy",
                _ => "Unknown"
            };

            markers.Add(new(meter.Id, meter.MeterNumber, meter.Latitude.Value, meter.Longitude.Value, status,
                meter.OwnerName, meter.Address, meter.ZoneName, meter.TariffCategory, meter.Status,
                Format.Date(meter.InstalledOn), meter.LastReadingKwh is { } reading ? Format.Kwh(reading, 2) : "No readings yet",
                meter.LastReadingAt is { } readingAt ? Format.DateTime(readingAt) : null, openCritical, acknowledgedCritical,
                warnings, latest is null ? null : new(string.IsNullOrWhiteSpace(latest.Message) ? latest.Type : latest.Message,
                    latest.Severity, latest.Status, Format.DateTime(latest.CreatedAt)), detailsUrl));
        }
        return new(markers, unmapped, alerts is not null);
    }
}

public sealed record MeterMapMarker(int Id, string MeterNumber, decimal Latitude, decimal Longitude, string MapStatus,
    string Owner, string Address, string Zone, string Tariff, string MeterStatus, string InstalledOn, string LastReading,
    string? LastReadingAt, int? OpenCritical, int? AcknowledgedCritical, int? Warnings, MeterMapAlert? LatestAlert,
    string DetailsUrl);

public sealed record MeterMapAlert(string Message, string Severity, string Status, string CreatedAt);

public sealed record UnmappedMeter(string MeterNumber, string Owner, string DetailsUrl);
