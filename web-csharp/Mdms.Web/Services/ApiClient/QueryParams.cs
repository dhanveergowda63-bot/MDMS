using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace Mdms.Web.Services.ApiClient;

/// <summary>Builds an API query string, leaving out empty values.</summary>
public sealed class QueryParams
{
    private readonly List<KeyValuePair<string, string?>> _items = [];

    public QueryParams Add(string key, object? value)
    {
        string? text = value switch
        {
            null => null,
            string s => string.IsNullOrWhiteSpace(s) ? null : s.Trim(),
            bool b => b ? "true" : "false",
            DateOnly d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            IFormattable f => f.ToString(null, CultureInfo.InvariantCulture),
            _ => value.ToString(),
        };
        if (text is not null) _items.Add(new(key, text));
        return this;
    }

    public string ToQueryString() => QueryString.Create(_items).ToUriComponent();
}
