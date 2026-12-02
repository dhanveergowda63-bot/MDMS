namespace Mdms.Security.Cors;

/// <summary>
/// Bound from the "Cors" config section. Only browser clients need an entry (the React app);
/// the C# web app calls the API server to server.
/// </summary>
public sealed class CorsSettings
{
    public const string SectionName = "Cors";
    public const string PolicyName = "WebClients";

    public string[] AllowedOrigins { get; set; } = [];

    internal bool IsValid() =>
        AllowedOrigins.Length > 0 && AllowedOrigins.All(IsExactOrigin);

    // Scheme + host + optional port only: no wildcard, path, query or fragment.
    private static bool IsExactOrigin(string origin) =>
        Uri.TryCreate(origin, UriKind.Absolute, out Uri? uri)
        && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
        && !origin.Contains('*')
        && uri.AbsolutePath == "/"
        && string.IsNullOrEmpty(uri.Query)
        && string.IsNullOrEmpty(uri.Fragment)
        && !origin.EndsWith('/');
}
