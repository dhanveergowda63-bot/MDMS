using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Primitives;

namespace Mdms.Web.Ui;

/// <summary>
/// Page, sort and filters live in the address (query string), so a refresh or a
/// shared link keeps them. These helpers build links that change one value.
/// </summary>
public static class UrlState
{
    /// <summary>The current URL with some query values replaced (null removes a value).</summary>
    public static string With(HttpRequest request, params (string Key, string? Value)[] changes)
    {
        var query = request.Query.ToDictionary(q => q.Key, q => q.Value, StringComparer.OrdinalIgnoreCase);
        foreach ((string key, string? value) in changes)
        {
            if (string.IsNullOrEmpty(value)) query.Remove(key);
            else query[key] = new StringValues(value);
        }
        var pairs = query.SelectMany(q => q.Value.Select(v => new KeyValuePair<string, string?>(q.Key, v)));
        return request.PathBase + request.Path + QueryString.Create(pairs).ToUriComponent();
    }

    /// <summary>Link for a sortable column header: same field toggles the direction; page goes back to 1.</summary>
    public static string Sort(HttpRequest request, string field, string? current) =>
        With(request, ("sort", current == field ? "-" + field : field), ("page", null));

    /// <summary>"↑", "↓" or "" for a column header.</summary>
    public static string SortArrow(string field, string? current) =>
        current == field ? "↑" : current == "-" + field ? "↓" : "";

    public static string AllowedSort(string? value, string fallback, params string[] fields)
    {
        string? field = value?.StartsWith('-') == true ? value[1..] : value;
        return Allowed(field, fields) is not null ? value! : fallback;
    }

    /// <summary>Returns the value only if it is one of the allowed ones (protects the API from bad input).</summary>
    public static string? Allowed(string? value, params string[] allowed) =>
        value is not null && allowed.Contains(value, StringComparer.Ordinal) ? value : null;
}
