using System.Globalization;
using System.Security.Claims;

namespace Mdms.Web.Infrastructure.Auth;

/// <summary>Claim names stored in the sign-in cookie, and helpers to read them.</summary>
public static class CurrentUser
{
    public const string UserIdClaim = "mdms:uid";
    public const string ZoneIdClaim = "mdms:zone";

    // The API's access token (JWT). It stays inside the encrypted, HttpOnly cookie and
    // never reaches the browser's JavaScript; BearerTokenHandler sends it to the API.
    public const string TokenClaim = "mdms:token";

    public static string? ApiToken(this ClaimsPrincipal user) => user.FindFirstValue(TokenClaim);

    public static int Id(this ClaimsPrincipal user) =>
        int.Parse(user.FindFirstValue(UserIdClaim) ?? throw new InvalidOperationException("Not signed in."), CultureInfo.InvariantCulture);

    /// <summary>The zone of a zone admin or customer; null for the enterprise admin.</summary>
    public static int? ZoneId(this ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ZoneIdClaim), NumberStyles.Integer, CultureInfo.InvariantCulture, out int id) ? id : null;

    /// <summary>A zone admin's zone. Zone pages always use this, never a zone id from the URL.</summary>
    public static int RequireZoneId(this ClaimsPrincipal user) =>
        user.ZoneId() ?? throw new InvalidOperationException("This account has no zone.");

    public static string Role(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Role) ?? "";

    public static string DisplayName(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Name) ?? "";

    public static string Email(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.Email) ?? "";

    public static ClaimsPrincipal Create(int id, string name, string email, string role, int? zoneId, string token)
    {
        var claims = new List<Claim>
        {
            new(UserIdClaim, id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, name),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, role),
            new(TokenClaim, token),
        };
        if (zoneId is int zone) claims.Add(new(ZoneIdClaim, zone.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "MdmsCookie"));
    }
}
