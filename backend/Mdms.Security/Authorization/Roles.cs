namespace Mdms.Security.Authorization;

/// <summary>Role values; must match the CHECK constraint on users.role.</summary>
public static class Roles
{
    public const string Enterprise = "enterprise";
    public const string ZoneAdmin = "zone_admin";
    public const string Customer = "customer";

    public static readonly IReadOnlySet<string> All =
        new HashSet<string>(StringComparer.Ordinal) { Enterprise, ZoneAdmin, Customer };

    public static bool IsValid(string? role) => role is not null && All.Contains(role);
}
