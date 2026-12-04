using System.Text.Json;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.Ui;

/// <summary>
/// The data a chart canvas carries in its data-chart attribute; wwwroot/js/charts.js draws it with Chart.js.
/// Only numbers and labels from the API: colours come from the CSS theme in the browser.
/// </summary>
public static class ChartSpec
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public static string Create(string type, IEnumerable<string> labels, IEnumerable<ChartSeries> series, string unit) =>
        JsonSerializer.Serialize(new
        {
            type,
            unit,
            labels,
            series = series.Select(s => new { label = s.Label, values = s.Values }),
        }, Json);
}
