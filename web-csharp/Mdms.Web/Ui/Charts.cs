using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Html;

namespace Mdms.Web.Ui;

/// <summary>
/// Draws the donut charts as SVG on the server (bar and line charts use Chart.js, see wwwroot/js/charts.js).
/// Every label is HTML-encoded.
/// </summary>
public static class Charts
{
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Default;
    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    public static IHtmlContent Donut(DonutViewModel model)
    {
        // A circle with circumference 100, so each dash length is the segment's percentage.
        const string radius = "15.9155";
        double offset = 25; // start at 12 o'clock
        var svg = new StringBuilder();
        svg.Append($"<svg class='donut__svg' viewBox='0 0 42 42' role='img' aria-label='{Encoder.Encode(model.Title)}'>");
        svg.Append($"<circle class='donut__track' cx='21' cy='21' r='{radius}'/>");
        foreach (DonutSegment s in model.Segments.Where(s => s.Value > 0))
        {
            double share = 100.0 * s.Value / model.Total;
            svg.Append($"<circle class='donut__segment donut__segment--{s.Tone}' cx='21' cy='21' r='{radius}' ");
            svg.Append($"stroke-dasharray='{N(share)} {N(100 - share)}' stroke-dashoffset='{N(offset)}'>");
            svg.Append($"<title>{Encoder.Encode(s.Label)}: {s.Value}</title></circle>");
            offset -= share;
        }
        svg.Append($"<text class='donut__total' x='21' y='22.5' text-anchor='middle'>{model.Total}</text></svg>");
        return new HtmlString(svg.ToString());
    }
}
