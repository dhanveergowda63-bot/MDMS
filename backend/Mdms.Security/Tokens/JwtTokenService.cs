using System.Globalization;
using System.Security.Claims;
using Mdms.Security.Authorization;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Mdms.Security.Tokens;

public sealed record AccessToken(string Token, DateTimeOffset ExpiresAt);

public interface IJwtTokenService
{
    /// <summary>Issues a signed access token. zoneId must be null for enterprise and set for the other roles.</summary>
    AccessToken CreateAccessToken(int userId, string role, int? zoneId);
}

public sealed class JwtTokenService : IJwtTokenService
{
    private readonly JwtOptions _options;
    private readonly TimeProvider _time;
    private readonly SigningCredentials _credentials;
    private readonly JsonWebTokenHandler _handler = new() { SetDefaultTimesOnTokenCreation = false };

    public JwtTokenService(IOptions<JwtOptions> options, TimeProvider time)
    {
        _options = options.Value;
        _time = time;
        _credentials = new SigningCredentials(_options.CreateSigningKey(), SecurityAlgorithms.HmacSha256);
    }

    public AccessToken CreateAccessToken(int userId, string role, int? zoneId)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(userId);
        if (!Roles.IsValid(role))
        {
            throw new ArgumentException($"Unknown role '{role}'.", nameof(role));
        }
        // Same rule as the users table CHECK: only enterprise has no zone.
        if ((role == Roles.Enterprise) != (zoneId is null))
        {
            throw new ArgumentException("zoneId must be null for enterprise and set for other roles.", nameof(zoneId));
        }

        var claims = new List<Claim>
        {
            new(SecurityClaims.UserId, userId.ToString(CultureInfo.InvariantCulture)),
            new(SecurityClaims.Role, role),
            new(SecurityClaims.TokenId, Guid.NewGuid().ToString("N")),
        };
        if (zoneId is int zone)
        {
            claims.Add(new Claim(SecurityClaims.ZoneId, zone.ToString(CultureInfo.InvariantCulture), ClaimValueTypes.Integer32));
        }

        DateTime now = _time.GetUtcNow().UtcDateTime;
        DateTime expires = now.AddMinutes(_options.AccessTokenMinutes);

        string token = _handler.CreateToken(new SecurityTokenDescriptor
        {
            Issuer = _options.Issuer,
            Audience = _options.Audience,
            Subject = new ClaimsIdentity(claims),
            IssuedAt = now,
            NotBefore = now,
            Expires = expires,
            SigningCredentials = _credentials,
        });

        return new AccessToken(token, new DateTimeOffset(expires, TimeSpan.Zero));
    }
}
