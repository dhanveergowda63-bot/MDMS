using Mdms.Web.Services.ApiClient;
using Mdms.Web.Ui;

namespace Mdms.Web.Services;

/// <summary>
/// Loads consumption from the API and puts it into the buckets of a <see cref="ConsumptionPeriod"/>.
/// Day uses the hourly endpoints; Week, Month and Year use the daily ones (one request each).
/// </summary>
public sealed class ConsumptionCharts(MetersApiClient meters, ZonesApiClient zones)
{
    /// <summary>One meter: GET /meters/{id}/readings/hourly or /meters/{id}/readings.</summary>
    public async Task<decimal[]> MeterAsync(int meterId, ConsumptionPeriod period, CancellationToken ct)
    {
        if (period.IsHourly)
        {
            var hours = await meters.HourlyAsync(meterId, period.Anchor, ct);
            return ConsumptionPeriod.BucketHours(hours.Select(h => (h.Hour, h.ConsumptionKwh)));
        }
        var days = await meters.ReadingsAsync(meterId, period.From, period.To, ct);
        return period.Bucket(days.Select(d => (d.Date, d.ConsumptionKwh)));
    }

    /// <summary>All meters of a zone: GET /zones/{id}/consumption/hourly or /zones/{id}/consumption.</summary>
    public async Task<decimal[]> ZoneAsync(int zoneId, ConsumptionPeriod period, CancellationToken ct)
    {
        if (period.IsHourly)
        {
            var hours = await zones.HourlyConsumptionAsync(zoneId, period.Anchor, ct);
            return ConsumptionPeriod.BucketHours(hours.Select(h => (h.Hour, h.TotalKwh)));
        }
        var days = await zones.ConsumptionAsync(zoneId, period.From, period.To, ct);
        return period.Bucket(days.Select(d => (d.Date, d.TotalKwh)));
    }

    /// <summary>The India date of the latest reading; today when there is none yet.</summary>
    public static DateOnly AnchorDay(DateTimeOffset? lastReading) =>
        DateOnly.FromDateTime(Format.ToIndia(lastReading ?? DateTimeOffset.UtcNow).DateTime);

    public static DateOnly AnchorDay(DateOnly? latestDay) => latestDay ?? AnchorDay((DateTimeOffset?)null);
}
