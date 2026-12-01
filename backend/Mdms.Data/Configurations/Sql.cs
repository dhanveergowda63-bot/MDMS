namespace Mdms.Data.Configurations;

internal static class Sql
{
    /// <summary>CHECK expression "column IN ('a', 'b')". Values come from constants, never user input.</summary>
    public static string In(string column, IEnumerable<string> values) =>
        $"{column} IN ({string.Join(", ", values.Select(v => $"'{v}'"))})";
}
