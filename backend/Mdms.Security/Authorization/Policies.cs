using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Authorization;

namespace Mdms.Security.Authorization;

/// <summary>Policy names for [Authorize(Policy = ...)] and RequireAuthorization(...).</summary>
public static class Policies
{
    public const string Enterprise = "Enterprise";
    public const string ZoneAdmin = "ZoneAdmin";
    public const string Customer = "Customer";

    /// <summary>Audit logs: enterprise sees all, zone admin only their zone.</summary>
    public const string EnterpriseOrZoneAdmin = "EnterpriseOrZoneAdmin";

    internal static void Configure(AuthorizationOptions options, bool requireAuthentication)
    {
        // Secure by default: every endpoint needs a valid token unless marked [AllowAnonymous].
        if (requireAuthentication)
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        }

        options.AddPolicy(Enterprise, p => p
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Enterprise));

        // Zone-bound roles must carry a zone claim, otherwise RequireZoneId() would fail later.
        options.AddPolicy(ZoneAdmin, p => p
            .RequireAuthenticatedUser()
            .RequireRole(Roles.ZoneAdmin)
            .RequireClaim(SecurityClaims.ZoneId));

        options.AddPolicy(Customer, p => p
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Customer)
            .RequireClaim(SecurityClaims.ZoneId));

        options.AddPolicy(EnterpriseOrZoneAdmin, p => p
            .RequireAuthenticatedUser()
            .RequireRole(Roles.Enterprise, Roles.ZoneAdmin));
    }
}
