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
