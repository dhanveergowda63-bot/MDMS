using System.Globalization;
using System.Security.Claims;
using Mdms.Contracts.Auth;

namespace Mdms.Web.Infrastructure.Auth;

/// <summary>The API tokens kept in the sign-in cookie.</summary>
public sealed record ApiTokens(string Access, DateTimeOffset AccessExpiresAt, string Refresh)
{
    public static ApiTokens From(LoginResponse login) => new(login.Token, login.ExpiresAt, login.RefreshToken);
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

    public static string? ApiToken(this ClaimsPrincipal user) => user.FindFirstValue(TokenClaim);

    /// <summary>All API tokens in the cookie, or null for a cookie made before refresh tokens.</summary>
    public static ApiTokens? ApiTokens(this ClaimsPrincipal user)
    {
        string? access = user.FindFirstValue(TokenClaim);
        string? refresh = user.FindFirstValue(RefreshTokenClaim);
        bool hasExpiry = DateTimeOffset.TryParse(user.FindFirstValue(TokenExpiresClaim), CultureInfo.InvariantCulture,
            DateTimeStyles.RoundtripKind, out DateTimeOffset expires);
        return access is null || refresh is null || !hasExpiry ? null : new ApiTokens(access, expires, refresh);
    }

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
    public static ClaimsPrincipal Create(LoginResponse login) =>
        Create(login.User.Id, login.User.Name, login.User.Email, login.User.Role, login.User.ZoneId, Auth.ApiTokens.From(login));

    public static ClaimsPrincipal Create(int id, string name, string email, string role, int? zoneId, ApiTokens tokens)
    {
        var claims = new List<Claim>
        {
            new(UserIdClaim, id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, name),
            new(ClaimTypes.Email, email),
            new(ClaimTypes.Role, role),
            new(TokenClaim, tokens.Access),
            new(TokenExpiresClaim, tokens.AccessExpiresAt.ToString("o", CultureInfo.InvariantCulture)),
            new(RefreshTokenClaim, tokens.Refresh),
        };
        if (zoneId is int zone) claims.Add(new(ZoneIdClaim, zone.ToString(CultureInfo.InvariantCulture)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "MdmsCookie"));
    }
}
