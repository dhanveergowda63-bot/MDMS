using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Tokens;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Auth;

/// <summary>
/// Issues refresh tokens. Rows are only added to the DbContext; the caller saves them
/// together with its own changes (same transaction as the login).
/// </summary>
public sealed class RefreshTokenCommands(MdmsDbContext db, IOptions<JwtOptions> options, TimeProvider clock)
{
    public (string RawToken, DateTimeOffset ExpiresAt) Issue(int userId, Guid familyId)
    {
        DateTimeOffset now = clock.GetUtcNow();
        DateTimeOffset expiresAt = now.AddDays(options.Value.RefreshTokenDays);
        var (rawToken, hash) = RefreshTokens.Create();

        db.RefreshTokens.Add(new RefreshToken
        {
            UserId = userId,
            TokenHash = hash,
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = expiresAt,
        });

        return (rawToken, expiresAt);
    }
}
