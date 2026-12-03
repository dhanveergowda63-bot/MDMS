namespace Mdms.Web.ViewModels.Shared;

/// <summary>One summary card (label, big value, optional hint).</summary>
public sealed record StatCardViewModel(string Label, string Value, string? Hint = null, string Tone = "neutral", string Icon = "zap");

/// <summary>Page numbers under a table. The API did the paging; this only draws the links.</summary>
public sealed record PagerViewModel(int Page, int PageSize, int TotalCount)
{
    public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)PageSize));
    public int From => TotalCount == 0 ? 0 : ((Page - 1) * PageSize) + 1;
    public int To => Math.Min(Page * PageSize, TotalCount);
}

public sealed record ChartPoint(string Label, decimal Value);

/// <summary>A simple bar chart drawn as SVG on the server (no chart library).</summary>
public sealed record BarChartViewModel(string Title, string Subtitle, IReadOnlyList<ChartPoint> Points, string Unit = "kWh");

public sealed record DonutSegment(string Label, int Value, string Tone);

/// <summary>A donut chart drawn as SVG (e.g. active vs deactivated users).</summary>
public sealed record DonutViewModel(string Title, string Subtitle, IReadOnlyList<DonutSegment> Segments)
{
    public int Total => Segments.Sum(s => s.Value);
}

public sealed record SelectOption(string Value, string Label);

/// <summary>An empty or error message inside a card.</summary>
public sealed record EmptyStateViewModel(string Title, string Message, string Icon = "list");
