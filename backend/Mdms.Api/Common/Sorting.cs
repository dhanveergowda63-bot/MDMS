using System.Linq.Expressions;

namespace Mdms.Api.Common;

/// <summary>
/// Sortable fields of a list: the key from the query string ("name") mapped to the property to order by.
/// "-name" sorts the same field descending.
/// </summary>
public sealed class SortMap<T> : Dictionary<string, Expression<Func<T, object?>>>
{
    public SortMap() : base(StringComparer.OrdinalIgnoreCase) { }
}

public static class SortingExtensions
{
    /// <summary>
    /// Orders by <paramref name="sort"/> ("field" or "-field"); an empty or unknown key falls back to
    /// <paramref name="defaultSort"/>. Add .ThenBy(x => x.Id) after it so pages are stable.
    /// </summary>
    public static IOrderedQueryable<T> SortBy<T>(this IQueryable<T> query, string? sort, SortMap<T> map, string defaultSort)
    {
        if (!TryParse(sort, map, out var key, out bool descending) && !TryParse(defaultSort, map, out key, out descending))
        {
            throw new ArgumentException($"Default sort '{defaultSort}' is not in the sort map.", nameof(defaultSort));
        }
        return descending ? query.OrderByDescending(key) : query.OrderBy(key);
    }

    private static bool TryParse<T>(string? sort, SortMap<T> map, out Expression<Func<T, object?>> key, out bool descending)
    {
        descending = sort?.StartsWith('-') == true;
        string field = descending ? sort![1..] : sort ?? "";
        return map.TryGetValue(field, out key!);
    }
}
