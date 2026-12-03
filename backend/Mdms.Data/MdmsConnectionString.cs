using Npgsql;

namespace Mdms.Data;

/// <summary>
/// Accepts either an Npgsql string (Host=...;Database=...) or a URL as Prisma and most hosts give it
/// (postgres://user:password@host:5432/db?sslmode=require), so the team can paste the URL as is.
/// </summary>
public static class MdmsConnectionString
{
    // Prisma Postgres free tier allows few connections per database; the whole team shares them.
    private const int PrismaMaxPoolSize = 3;

    public static string Normalize(string value)
    {
        var builder = IsUrl(value) ? FromUrl(value) : new NpgsqlConnectionStringBuilder(value);

        if (builder.Host?.EndsWith(".prisma.io", StringComparison.OrdinalIgnoreCase) == true)
        {
            if (builder.MaxPoolSize == new NpgsqlConnectionStringBuilder().MaxPoolSize)
                builder.MaxPoolSize = PrismaMaxPoolSize;
            // The pooled host does not support DISCARD ALL between sessions.
            builder.NoResetOnClose = true;
            if (builder.SslMode is SslMode.Disable or SslMode.Allow or SslMode.Prefer)
                builder.SslMode = SslMode.Require;
        }

        return builder.ConnectionString;
    }

    /// <summary>Host and database only, for logs. Never log the full string.</summary>
    public static string Describe(string normalized)
    {
        var b = new NpgsqlConnectionStringBuilder(normalized);
        return $"{b.Host}/{b.Database}";
    }

    private static bool IsUrl(string value) =>
        value.StartsWith("postgres://", StringComparison.OrdinalIgnoreCase)
        || value.StartsWith("postgresql://", StringComparison.OrdinalIgnoreCase);

    private static NpgsqlConnectionStringBuilder FromUrl(string value)
    {
        var uri = new Uri(value);
        string[] userInfo = uri.UserInfo.Split(':', 2);

        var builder = new NpgsqlConnectionStringBuilder
        {
            Host = uri.Host,
            Port = uri.IsDefaultPort || uri.Port <= 0 ? 5432 : uri.Port,
            Database = Uri.UnescapeDataString(uri.AbsolutePath.TrimStart('/')),
            Username = Uri.UnescapeDataString(userInfo[0]),
        };
        if (userInfo.Length == 2) builder.Password = Uri.UnescapeDataString(userInfo[1]);

        foreach (string pair in uri.Query.TrimStart('?').Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            string[] kv = pair.Split('=', 2);
            string key = Uri.UnescapeDataString(kv[0]).ToLowerInvariant();
            string val = kv.Length == 2 ? Uri.UnescapeDataString(kv[1]) : string.Empty;
            if (key == "sslmode")
                builder.SslMode = val.ToLowerInvariant() switch
                {
                    "disable" => SslMode.Disable,
                    "allow" => SslMode.Allow,
                    "prefer" => SslMode.Prefer,
                    "require" => SslMode.Require,
                    "verify-ca" => SslMode.VerifyCA,
                    "verify-full" => SslMode.VerifyFull,
                    _ => throw new FormatException($"Unknown sslmode '{val}' in the connection URL."),
                };
            // Other URL options (e.g. Prisma's api_key) mean nothing to Npgsql and are skipped.
        }

        return builder;
    }
}
