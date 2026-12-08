using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Bills;
using Mdms.Contracts.Consumption;
using Mdms.Contracts.Zones;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Shared;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace Mdms.Web.Services.Pdf;

/// <summary>
/// The PDF downloads (QuestPDF, Community licence). Each one starts with the same header: title,
/// selected period, zone/meter context and the time it was generated (India time). The PDFs only
/// lay out what the API returned; no amounts are recalculated here.
/// </summary>
public static class PdfReports
{
    private const string Ink = "#1f2328";
    private const string Muted = "#5f6670";
    private const string Rule = "#d0d4da";
    private const string HeadFill = "#eef0f3";

    /// <summary>Header lines below the title, e.g. ("Zone", "Mangalore (ID 1)").</summary>
    public sealed record Header(string Title, string Period, IReadOnlyList<(string Label, string Value)> Context, DateTimeOffset GeneratedAt);

    private sealed record Column(string Title, float Width, bool Numeric = false);

    public static string FileName(string what, DateTimeOffset now) =>
        $"MDMS-{what}-{Format.ToIndia(now):yyyy-MM-dd}.pdf";

    // ---- the three documents ----

    /// <summary>The customer's bill: the stored bill values and its stored daily rows.</summary>
    public static byte[] Bill(BillDetailsDto details, DateTimeOffset now)
    {
        var b = details.Bill;
        var days = details.Days;
        var monthEnd = b.Month.AddMonths(1).AddDays(-1);
        string meters = days.Count == 0 ? Format.Empty : string.Join(", ", days.Select(d => d.MeterNumber).Distinct());

        var header = new Header($"Electricity bill · {Format.Month(b.Month)}", $"{Format.Date(b.Month)} – {Format.Date(monthEnd)}",
            [("Customer", $"{b.CustomerName} (ID {b.CustomerId})"), ("Meter", meters), ("Bill", $"#{b.Id}")], now);

        var amounts = new List<(string Label, string Value)>();
        if (b.EnergyCharge is { } energy) amounts.Add(("Energy charge", Format.Money(energy, 2)));
        if (b.FixedCharge is { } fixedCharge) amounts.Add(("Fixed charge", Format.Money(fixedCharge, 2)));
        if (b.TaxAmount is { } tax) amounts.Add(("Tax", Format.Money(tax, 2)));
        amounts.Add(("Bill amount", Format.Money(b.Amount, 2)));
        if (b.LateFee > 0) amounts.Add(("Late fee", Format.Money(b.LateFee, 2)));
        amounts.Add((b.Status == "Paid" ? "Total paid" : "Total to pay", Format.Money(b.AmountDue, 2)));

        return Render(header, portrait: true, col =>
        {
            KeyValues(col,
            [
                ("Billing month", Format.Month(b.Month)),
                ("Units used", Format.Kwh(b.UnitsKwh, 2)),
                .. amounts,
                ("Generated on", Format.Date(b.GeneratedOn)),
                ("Due date", Format.Date(b.DueDate)),
                ("Status", b.Status),
                ("Paid on", Format.Date(b.PaidOn)),
            ]);

            col.Item().PaddingTop(6).Text("Daily breakdown").FontSize(11).SemiBold();
            if (days.Count == 0)
            {
                col.Item().Text("Daily readings are not available for this bill.").FontColor(Muted);
                return;
            }
            Table(col,
                [new("Date", 2), new("Meter", 2), new("Meter reading", 2, true), new("Consumption", 2, true), new("Cost", 2, true)],
                days.Select(d => new[] { Format.Date(d.Day), d.MeterNumber, Format.Kwh(d.ReadingKwh, 2), Format.Kwh(d.ConsumptionKwh, 2), Format.Money(d.Cost, 2) }),
                ["Total", "", "", Format.Kwh(days.Sum(d => d.ConsumptionKwh), 2), Format.Money(days.Sum(d => d.Cost), 2)]);
            col.Item().Text("Amounts are the values stored with the bill; this document does not recalculate tariffs.")
                .FontSize(8).FontColor(Muted);
        });
    }

    /// <summary>A zone's daily consumption over the chosen period.</summary>
    public static byte[] ZoneConsumption(ZoneDto zone, DateOnly from, DateOnly to, IReadOnlyList<ZoneDailyConsumptionDto> rows, DateTimeOffset now)
    {
        var header = new Header("Zone consumption report", $"{Format.Date(from)} – {Format.Date(to)}",
            [("Zone", $"{zone.Name} (ID {zone.Id})"), ("Location", $"{zone.Location}, {zone.Pincode}"), ("Meters in zone", Format.Number(zone.TotalMeters))], now);

        return Render(header, portrait: true, col =>
        {
            decimal total = rows.Sum(r => r.TotalKwh);
            var peak = rows.OrderByDescending(r => r.TotalKwh).FirstOrDefault();
            KeyValues(col,
            [
                ("Total consumption", Format.Kwh(total, 2)),
                ("Days with readings", $"{rows.Count} of {to.DayNumber - from.DayNumber + 1}"),
                ("Daily average", rows.Count == 0 ? Format.Empty : Format.Kwh(total / rows.Count, 2)),
                ("Peak day", peak is null ? Format.Empty : $"{Format.Date(peak.Date)} · {Format.Kwh(peak.TotalKwh, 2)}"),
            ]);

            col.Item().PaddingTop(6).Text("Daily consumption").FontSize(11).SemiBold();
            if (rows.Count == 0)
            {
                col.Item().Text("No readings in this period.").FontColor(Muted);
                return;
            }
            Table(col,
                [new("Date", 3), new("Total", 3, true), new("Meters reporting", 2, true), new("Average per meter", 3, true)],
                rows.OrderBy(r => r.Date).Select(r => new[]
                {
                    Format.Date(r.Date), Format.Kwh(r.TotalKwh, 2), Format.Number(r.MeterCount), Format.Kwh(r.AvgKwhPerMeter, 2),
                }),
                ["Total", Format.Kwh(total, 2), "", ""]);
        });
    }

    public static byte[] SelectedMeterConsumption(ZoneDto zone, DateOnly from, DateOnly to,
        IReadOnlyList<ChartSeries> series, DateTimeOffset now)
    {
        var header = new Header("Meter consumption report", $"{Format.Date(from)} – {Format.Date(to)}",
            [("Zone", $"{zone.Name} (ID {zone.Id})"), ("Meters", string.Join(", ", series.Select(s => s.Label)))], now);
        var rows = series.SelectMany(s => s.Values.Select((kwh, i) => new[]
        {
            Format.Date(from.AddDays(i)), s.Label, Format.Kwh(kwh, 2)
        }));
        return Render(header, portrait: true, col =>
            Table(col, [new("Date", 3), new("Meter", 3), new("Consumption", 3, true)], rows,
                ["Total", "", Format.Kwh(series.Sum(s => s.Values.Sum()), 2)]));
    }

    /// <summary>The audit log with the filters the page had.</summary>
    public static byte[] AuditLog(IReadOnlyList<AuditLogDto> logs, int totalCount, DateOnly? from, DateOnly? to,
        string filters, DateTimeOffset now)
    {
        string period = (from, to) switch
        {
            (null, null) => "All dates",
            (DateOnly f, null) => $"From {Format.Date(f)}",
            (null, DateOnly t) => $"Up to {Format.Date(t)}",
            (DateOnly f, DateOnly t) => $"{Format.Date(f)} – {Format.Date(t)}",
        };
        string entries = logs.Count < totalCount
            ? $"{Format.Number(logs.Count)} of {Format.Number(totalCount)} (the newest that fit one export; narrow the filters for the rest)"
            : Format.Number(logs.Count);
        var header = new Header("Audit log export", period,
            [("Scope", "All zones"), ("Filters", filters), ("Entries", entries)], now);

        return Render(header, portrait: false, col =>
        {
            if (logs.Count == 0)
            {
                col.Item().Text("No entries match these filters.").FontColor(Muted);
                return;
            }
            Table(col,
                [new("Log ID", 1.2f), new("Timestamp (IST)", 2.4f), new("User", 3), new("Zone", 1), new("Action", 4), new("Resource", 3), new("Status", 1.4f)],
                logs.Select(l => new[]
                {
                    l.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    Format.DateTime(l.LoggedAt),
                    l.UserName is null ? "Unknown" : $"{l.UserName} ({(l.Role is null ? "?" : Roles.Label(l.Role))})",
                    l.ZoneId?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? Format.Empty,
                    l.ActionType,
                    l.ResourceId is null ? l.ResourceType : $"{l.ResourceType} {l.ResourceId}",
                    l.Status,
                }),
                footer: null);
        });
    }

    // ---- layout ----

    private static byte[] Render(Header h, bool portrait, Action<ColumnDescriptor> body) =>
        Document.Create(doc => doc.Page(page =>
        {
            page.Size(portrait ? PageSizes.A4 : PageSizes.A4.Landscape());
            page.Margin(32);
            page.DefaultTextStyle(t => t.FontSize(9).FontColor(Ink));

            page.Header().Column(col =>
            {
                col.Item().Text("MDMS · Meter Data Management System").FontSize(8).FontColor(Muted);
                col.Item().PaddingTop(2).Text(h.Title).FontSize(16).Bold();
                col.Item().PaddingTop(4).Text(t => { t.Span("Period: ").SemiBold(); t.Span(h.Period); });
                foreach (var (label, value) in h.Context)
                {
                    col.Item().Text(t => { t.Span(label + ": ").SemiBold(); t.Span(value); });
                }
                col.Item().Text(t => { t.Span("Generated: ").SemiBold(); t.Span(Format.DateTime(h.GeneratedAt) + " IST"); });
                col.Item().PaddingTop(6).LineHorizontal(0.75f).LineColor(Rule);
            });

            page.Content().PaddingTop(10).Column(col =>
            {
                col.Spacing(8);
                body(col);
            });

            page.Footer().Row(row =>
            {
                row.RelativeItem().Text($"{h.Title} · generated {Format.DateTime(h.GeneratedAt)} IST").FontSize(7.5f).FontColor(Muted);
                row.AutoItem().Text(t =>
                {
                    t.DefaultTextStyle(s => s.FontSize(7.5f).FontColor(Muted));
                    t.Span("Page ");
                    t.CurrentPageNumber();
                    t.Span(" of ");
                    t.TotalPages();
                });
            });
        })).GeneratePdf();

    private static void KeyValues(ColumnDescriptor col, IReadOnlyList<(string Label, string Value)> items) =>
        col.Item().Table(table =>
        {
            table.ColumnsDefinition(c => { c.ConstantColumn(130); c.RelativeColumn(); });
            foreach (var (label, value) in items)
            {
                table.Cell().BorderBottom(0.5f).BorderColor(Rule).PaddingVertical(3).Text(label).FontColor(Muted);
                table.Cell().BorderBottom(0.5f).BorderColor(Rule).PaddingVertical(3).Text(value).SemiBold();
            }
        });

    private static void Table(ColumnDescriptor col, IReadOnlyList<Column> columns, IEnumerable<string[]> rows, string[]? footer)
    {
        static IContainer Align(IContainer c, bool numeric) => numeric ? c.AlignRight() : c.AlignLeft();

        col.Item().Table(table =>
        {
            table.ColumnsDefinition(c =>
            {
                foreach (var column in columns) c.RelativeColumn(column.Width);
            });
            // The header row repeats on every page.
            table.Header(head =>
            {
                foreach (var column in columns)
                    Align(head.Cell().Background(HeadFill).Padding(4), column.Numeric).Text(column.Title).SemiBold();
            });
            foreach (var row in rows)
            {
                for (int i = 0; i < columns.Count; i++)
                    Align(table.Cell().BorderBottom(0.5f).BorderColor(Rule).Padding(4), columns[i].Numeric).Text(row[i]);
            }
            if (footer is not null)
            {
                for (int i = 0; i < columns.Count; i++)
                    Align(table.Cell().Padding(4), columns[i].Numeric).Text(footer[i]).Bold();
            }
        });
    }
}
