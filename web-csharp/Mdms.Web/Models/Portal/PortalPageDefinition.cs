namespace Mdms.Web.Models.Portal;

public sealed record PageStat(string Label, string Value, string Hint, string Icon);

public sealed record PageColumn(string Label, string Key);

public sealed class PortalPageDefinition
{
    public required string Role { get; init; }
    public required string RoleLabel { get; init; }
    public required string Slug { get; init; }
    public required string Title { get; init; }
    public required string Subtitle { get; init; }
    public required string Endpoint { get; init; }
    public string Kind { get; init; } = "table";
    public string? ChartTitle { get; init; }
    public string? ActionLabel { get; init; }
    public IReadOnlyList<PageStat> Stats { get; init; } = [];
    public IReadOnlyList<PageColumn> Columns { get; init; } = [];
    public IReadOnlyList<string> Filters { get; init; } = [];
    public IReadOnlyList<string> Tabs { get; init; } = [];
    public IReadOnlyList<(string Label, string Url)> QuickLinks { get; init; } = [];
}
