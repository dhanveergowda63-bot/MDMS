using Mdms.Contracts.Dashboards;
using Mdms.Contracts.Meters;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.Services;

/// <summary>
/// Loads consumption from the API and puts it into the buckets of a <see cref="ConsumptionPeriod"/>.
/// Day uses the hourly endpoints; Week, Month and Year use the daily ones (one request each).
/// </summary>
public sealed class ConsumptionCharts(MetersApiClient meters, ZonesApiClient zones)
{
    /// <summary>One meter: GET /meters/{id}/readings/hourly or /meters/{id}/readings.</summary>
    public async Task<TimeChartViewModel> MeterAsync(MeterDto meter, string? range, DateOnly? date, CancellationToken ct)
    {
        // The same timestamp caps the aggregate and seeds the exclusive incremental cursor.
        var cutoff = meter.LastReadingAt;
        var period = ConsumptionPeriod.Create(range, date ?? AnchorDay(cutoff));
        decimal[] values;
        bool hasReadings;
        if (cutoff is null)
        {
            // Start before any supported reading so a backlog larger than one page is still drained from its start.
            values = new decimal[period.Labels.Count];
            hasReadings = false;
        }
        else if (period.IsHourly)
        {
            var hours = await meters.HourlyAsync(meter.Id, period.Anchor, ct, cutoff);
            values = ConsumptionPeriod.BucketHours(hours.Select(h => (h.Hour, h.ConsumptionKwh)));
            hasReadings = hours.Count > 0;
        }
        else
        {
            var days = await meters.ReadingsAsync(meter.Id, period.From, date ?? period.To, ct, cutoff);
            values = period.Bucket(days.Select(d => (d.Date, d.ConsumptionKwh)));
            hasReadings = days.Count > 0;
        }
        return new("Consumption", $"Meter {meter.MeterNumber}", period, "bar", [new ChartSeries(meter.MeterNumber, values)])
        {
            Baseline = new(cutoff ?? DateTimeOffset.MinValue, date.HasValue, hasReadings)
        };
    }

    public static TrendChartViewModel ZoneDashboard(ZoneDashboardDto? summary, bool monthly, string? error = null)
    {
        var history = summary?.History.OrderBy(d => d.Date).ToList() ?? [];
        List<ChartPoint> points = [];
        if (history.Count > 0)
        {
            var latest = history[^1].Date;
            points = monthly
                ? history.Where(d => d.Date.Year == latest.Year && d.Date.Month == latest.Month)
                    .GroupBy(d => (d.Date.Day - 1) / 7 + 1)
                    .Select(g => new ChartPoint($"Week {g.Key}", g.Sum(d => d.TotalKwh))).ToList()
                : history.TakeLast(7).Select(d => new ChartPoint(Format.Date(d.Date), d.TotalKwh)).ToList();
        }
        return new("Zone consumption", monthly ? "Total kWh per week, this month" : "Total kWh per day, last 7 days",
            monthly ? "bar" : "line", points.Select(p => p.Label).ToList(),
            [new ChartSeries("Consumption", points.Select(p => p.Value).ToList())])
        {
            Live = new("zone", points.Count > 0, "No zone readings yet.", error),
        };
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
