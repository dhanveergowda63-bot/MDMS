namespace Mdms.Web.Infrastructure.Auth;

/// <summary>Role values, the same as users.role in the API.</summary>
public static class Roles
{
    public const string Enterprise = "enterprise";
    public const string ZoneAdmin = "zone_admin";
    public const string Customer = "customer";

    public static readonly string[] All = [Enterprise, ZoneAdmin, Customer];

    /// <summary>The URL area of each role: /user, /zone or /enterprise.</summary>
    public static string AreaOf(string role) => role switch
    {
        Enterprise => "enterprise",
        ZoneAdmin => "zone",
        _ => "user",
    };

    public static string Label(string? role) => role switch
    {
        Enterprise => "Enterprise",
        ZoneAdmin => "Zone admin",
        Customer => "End-user",
        _ => role ?? "",
    };

    /// <summary>Where a role lands after signing in.</summary>
    public static string HomePath(string role) => $"/{AreaOf(role)}/dashboard";
}
