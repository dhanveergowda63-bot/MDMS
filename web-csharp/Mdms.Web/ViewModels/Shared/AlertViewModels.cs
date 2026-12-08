using Mdms.Contracts.Alerts;

namespace Mdms.Web.ViewModels.Shared;

public sealed record AlertTableViewModel(
    IReadOnlyList<AlertDto> Alerts, bool ShowZone, string? Sort = null, string? Workspace = null, string? ReturnUrl = null)
{
    public bool CanManage => ReturnUrl is not null && Workspace is "enterprise" or "zone";
}

public sealed record AlertActionViewModel(AlertDto Alert, bool Resolving, string ReturnUrl, string? Note = null)
{
    public string ActionLabel => Resolving ? "Resolve" : "Acknowledge";
}

public static class AlertLinks
{
    public const string Unresolved = "Unresolved";
    private const string CriticalFilters = "?severity=Critical&status=" + Unresolved;

    public static string EnterpriseCritical(int? zoneId = null) =>
        "/enterprise/alerts" + CriticalFilters + (zoneId is { } id ? $"&zoneId={id}" : "");

    public static string ZoneCritical(int? meterId = null) =>
        "/zone/alerts" + CriticalFilters + (meterId is { } id ? $"&meterId={id}" : "");
}
