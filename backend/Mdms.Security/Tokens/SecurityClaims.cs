namespace Mdms.Security.Tokens;

/// <summary>Claim names inside the access token. Inbound claim mapping is off, so these arrive as is.</summary>
public static class SecurityClaims
{
    public const string UserId = "sub";
    public const string Role = "role";
    public const string ZoneId = "zoneId";
    public const string TokenId = "jti";
}
