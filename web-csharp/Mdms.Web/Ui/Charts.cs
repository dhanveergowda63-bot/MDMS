using System.Globalization;
using System.Text;
using System.Text.Encodings.Web;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Html;

namespace Mdms.Web.Ui;

/// <summary>
/// Draws simple charts as SVG on the server: no chart library and no JavaScript needed.
/// Every label is HTML-encoded.
/// </summary>
public static class Charts
{
    private static readonly HtmlEncoder Encoder = HtmlEncoder.Default;
    private static string N(double value) => value.ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>
    /// Bars drawn with HTML and CSS heights, so the text stays a normal size at any width.
    /// The scale on the left shows 0, half and the maximum.
    /// </summary>
    public static IHtmlContent Bar(BarChartViewModel model)
    {
        decimal max = model.Points.Count == 0 ? 0 : model.Points.Max(p => p.Value);
        decimal scaleMax = max <= 0 ? 1 : max * 1.1m;
        bool thinLabels = model.Points.Count > 14;
        string unit = Encoder.Encode(model.Unit);

        var html = new StringBuilder();
        html.Append($"<div class='bars' role='img' aria-label='{Encoder.Encode(model.Title)}'>");
        html.Append("<div class='bars__scale' aria-hidden='true'>");
        html.Append($"<span>{Format.Number(scaleMax, 0)}</span><span>{Format.Number(scaleMax / 2, 0)}</span><span>0</span></div>");
        html.Append("<div class='bars__plot'>");
        for (int i = 0; i < model.Points.Count; i++)
        {
            ChartPoint p = model.Points[i];
            string label = Encoder.Encode(p.Label);
            double percent = (double)(p.Value / scaleMax) * 100;
            string shown = !thinLabels || i % 3 == 0 ? label : "";
            html.Append($"<div class='bars__col' title='{label}: {Format.Number(p.Value, 2)} {unit}'>");
            html.Append($"<div class='bars__track'><div class='bars__bar' style='height:{N(percent)}%'></div></div>");
            html.Append($"<span class='bars__label'>{shown}</span></div>");
        }
        html.Append("</div></div>");
        return new HtmlString(html.ToString());
    }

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
