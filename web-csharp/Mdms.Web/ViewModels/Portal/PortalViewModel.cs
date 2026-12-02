using System.Text.Json;
using Mdms.Web.Models.Portal;

namespace Mdms.Web.ViewModels.Portal;

public sealed class PortalViewModel
{
    public required PortalPageDefinition Page { get; init; }
    public required string CurrentPath { get; init; }
    public required IReadOnlyList<NavigationItem> Navigation { get; init; }
    public JsonElement? ApiData { get; set; }
    public string? ApiError { get; set; }
    public IReadOnlyList<IReadOnlyDictionary<string, string?>> Rows { get; set; } = [];
}
