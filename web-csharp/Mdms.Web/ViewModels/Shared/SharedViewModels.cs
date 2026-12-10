namespace Mdms.Web.ViewModels.Shared;

/// <summary>One summary card (label, big value, optional hint).</summary>
public sealed record StatCardViewModel(string Label, string Value, string? Hint = null, string Tone = "neutral", string Icon = "zap")
{
    public string? Link { get; init; }
    public string? RefreshKey { get; init; }
}

public sealed record DashboardSyncViewModel(string Url, string Kind, DateTimeOffset? SyncedAt,
    int? MeterId = null, DateTimeOffset? Cursor = null);

/// <summary>
/// The "Today's Cumulative Consumption" card (_TodayConsumption). The browser fetches RefreshUrl
/// (a DashboardRefreshController action) and redraws every 10 s. ByZone = the enterprise layout:
/// the enterprise total plus a second card with one line per zone, from the same request.
/// </summary>
public sealed record TodayConsumptionViewModel(string RefreshUrl, string Title, string Subtitle, bool ByZone = false);

/// <summary>Page numbers under a table. The API did the paging; this only draws the links.</summary>
public sealed record PagerViewModel(int Page, int PageSize, int TotalCount)
{
    public string PageKey { get; init; } = "page";
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public int From => TotalCount == 0 ? 0 : ((Page - 1) * PageSize) + 1;
    public int To => Math.Min(Page * PageSize, TotalCount);
}

public sealed record ChartPoint(string Label, decimal Value);

/// <summary>A bar chart of categories (meters per zone, alerts by severity …), drawn by Chart.js.</summary>
public sealed record BarChartViewModel(string Title, string Subtitle, IReadOnlyList<ChartPoint> Points, string Unit = "kWh", string? Error = null)
{
    public string? LiveKey { get; init; }
}

/// <summary>One line or set of bars in a chart.</summary>
public sealed record ChartSeries(string Label, IReadOnlyList<decimal> Values);

public sealed record MeterChartBaseline(DateTimeOffset Cursor, bool Pinned, bool HasReadings);

public sealed record LiveChartViewModel(string Key, bool HasReadings, string EmptyMessage, string? Error = null);

/// <summary>
/// A consumption chart with the Day / Week / Month / Year switch, drawn by Chart.js.
/// <paramref name="Type"/> is "bar" or "line"; one series per meter or zone.
/// </summary>
public sealed record TimeChartViewModel(
    string Title,
    string Subtitle,
    Mdms.Web.Ui.ConsumptionPeriod Period,
    string Type,
    IReadOnlyList<ChartSeries> Series,
    string Unit = "kWh")
{
    public MeterChartBaseline? Baseline { get; init; }
    public IReadOnlyList<string> Labels => Period.Labels;
    public bool HasData => Series.Any(s => s.Values.Any(v => v != 0));
    public TrendChartViewModel Body => new(Title, Period.Description, Type, Labels, Series, Unit)
    {
        Live = Baseline is { } baseline
            ? new("meter", baseline.HasReadings, "No readings in this period.")
            : null,
    };
}

/// <summary>
/// A chart over any labels (days of a chosen period …) without the range switch; drawn by
/// _ChartBody.cshtml. <paramref name="Caption"/> is added to the chart's accessible name.
/// </summary>
public sealed record TrendChartViewModel(
    string Title,
    string Caption,
    string Type,
    IReadOnlyList<string> Labels,
    IReadOnlyList<ChartSeries> Series,
    string Unit = "kWh")
{
    public LiveChartViewModel? Live { get; init; }
    public bool HasData => Series.Any(s => s.Values.Any(v => v != 0));
}

public sealed record DonutSegment(string Label, int Value, string Tone);

/// <summary>A donut chart drawn as SVG (e.g. active vs deactivated users).</summary>
public sealed record DonutViewModel(string Title, string Subtitle, IReadOnlyList<DonutSegment> Segments)
{
    public int Total => Segments.Sum(s => s.Value);
}

public sealed record SelectOption(string Value, string Label);

/// <summary>An empty or error message inside a card.</summary>
public sealed record EmptyStateViewModel(string Title, string Message, string Icon = "list");
