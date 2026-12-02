using System.Text.Json;

namespace Mdms.Web.Models;

public sealed record NavigationItem(string Label, string Url, string Icon);

public sealed class PortalViewModel
{
    public string Role { get; init; } = "enterprise";
    public string RoleLabel { get; init; } = "Enterprise";
    public string PageTitle { get; init; } = "Dashboard";
    public string Subtitle { get; init; } = "Monitor your meter data management system.";
    public string CurrentPath { get; init; } = "/enterprise/dashboard";
    public IReadOnlyList<NavigationItem> Navigation { get; init; } = [];
    public string ApiEndpoint { get; init; } = "api/dashboard/enterprise";
    public JsonElement? ApiData { get; set; }
    public string? ApiError { get; set; }
}
