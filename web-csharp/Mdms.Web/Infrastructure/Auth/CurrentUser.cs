using System.Globalization;
using System.Security.Claims;
using Mdms.Contracts.Auth;

namespace Mdms.Web.Infrastructure.Auth;

/// <summary>
/// The API session kept in the sign-in cookie: the tokens, the Enterprise inactivity limit
/// and when the user was last active on the site.
/// </summary>
public sealed record ApiSession(string Access, DateTimeOffset AccessExpiresAt, string Refresh, int IdleMinutes, DateTimeOffset LastSeen)
{
    public static ApiSession From(LoginResponse login, DateTimeOffset lastSeen) =>
        new(login.Token, login.ExpiresAt, login.RefreshToken, login.IdleTimeoutMinutes, lastSeen);
}

/// <summary>Claim names stored in the sign-in cookie, and helpers to read them.</summary>
public static class CurrentUser
{
    public const string UserIdClaim = "mdms:uid";
    public const string ZoneIdClaim = "mdms:zone";

    // The API's access token (JWT). It stays inside the encrypted, HttpOnly cookie and
    // never reaches the browser's JavaScript; BearerTokenHandler sends it to the API.
    public const string TokenClaim = "mdms:token";
    public const string TokenExpiresClaim = "mdms:token-exp";
    // The API refresh token, swapped for a new access token by ApiSessionRefresher.
    public const string RefreshTokenClaim = "mdms:refresh";
    // Enterprise auto-logout: the limit in minutes and the last request (see ApiSessionRefresher).
    public const string IdleMinutesClaim = "mdms:idle";
    public const string LastSeenClaim = "mdms:seen";

    public static string? ApiToken(this ClaimsPrincipal user) => user.FindFirstValue(TokenClaim);

    /// <summary>The API session in the cookie, or null for a cookie made before refresh tokens.</summary>
    public static ApiSession? ApiSession(this ClaimsPrincipal user)
    {
        string? access = user.FindFirstValue(TokenClaim);
        string? refresh = user.FindFirstValue(RefreshTokenClaim);
        if (access is null || refresh is null
            || !TryParseTime(user.FindFirstValue(TokenExpiresClaim), out DateTimeOffset expires)
            || !TryParseTime(user.FindFirstValue(LastSeenClaim), out DateTimeOffset seen)
            || !int.TryParse(user.FindFirstValue(IdleMinutesClaim), NumberStyles.Integer, CultureInfo.InvariantCulture, out int idle)
            || idle <= 0)
        {
            return null;
        }
        return new ApiSession(access, expires, refresh, idle, seen);
    }

    private static bool TryParseTime(string? value, out DateTimeOffset time) =>
        DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out time);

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

    /// <summary>The signed-in user from a login or refresh answer of the API.</summary>
    public static ClaimsPrincipal Create(LoginResponse login, DateTimeOffset lastSeen) =>
        Create(login.User.Id, login.User.Name, login.User.Email, login.User.Role, login.User.ZoneId, Auth.ApiSession.From(login, lastSeen));

    public static ClaimsPrincipal Create(int id, string name, string email, string role, int? zoneId, ApiSession api)
    {
        var claims = new List<Claim>
        {
            new(UserIdClaim, id.ToString(CultureInfo.InvariantCulture)),
            // Stable id for the antiforgery tokens. Without it they hash every claim, and the
            // last-seen time and API tokens below change every 15 s, so a form saved later got 400.
            new(ClaimTypes.NameIdentifier, id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, name),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, role),
            new(TokenClaim, api.Access),
            new(TokenExpiresClaim, api.AccessExpiresAt.ToString("o", CultureInfo.InvariantCulture)),
            new(RefreshTokenClaim, api.Refresh),
            new(IdleMinutesClaim, api.IdleMinutes.ToString(CultureInfo.InvariantCulture)),
            new(LastSeenClaim, api.LastSeen.ToString("o", CultureInfo.InvariantCulture)),
        };
        if (zoneId is int zone) claims.Add(new(ZoneIdClaim, zone.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "MdmsCookie"));
    }
}
