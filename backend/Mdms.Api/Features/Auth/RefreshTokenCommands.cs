using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Contracts.Auth;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Tokens;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Auth;

/// <summary>
/// Issues and rotates refresh tokens. Every refresh replaces the token with a new one of the same
/// family; a token used a second time means a copy exists, so the whole family is revoked.
/// </summary>
public sealed class RefreshTokenCommands(
    MdmsDbContext db,
    IOptions<JwtOptions> options,
    TimeProvider clock,
    IJwtTokenService jwt,
    AuditWriter audit,
    SessionPolicy sessionPolicy)
{
    private const string SessionExpired = "Your session has expired. Please sign in again.";

    public (string RawToken, DateTimeOffset ExpiresAt, RefreshToken Row) Issue(
        int userId, Guid familyId, DateTimeOffset? expiresAt = null)
    {
        DateTimeOffset now = clock.GetUtcNow();
        // Login: a fresh 7 days. Refresh: the new token keeps the old token's end date.
        DateTimeOffset expires = expiresAt ?? now.AddDays(options.Value.RefreshTokenDays);
        var (rawToken, hash) = RefreshTokens.Create();

        var row = new RefreshToken
        {
            UserId = userId,
            TokenHash = hash,
            FamilyId = familyId,
            CreatedAt = now,
            ExpiresAt = expires,
        };
        db.RefreshTokens.Add(row);

        return (rawToken, expires, row);
    }

    public async Task<CommandResult<LoginResponse>> RotateAsync(string rawToken, CancellationToken ct)
    {
        DateTimeOffset now = clock.GetUtcNow();
        byte[] hash = RefreshTokens.Hash(rawToken);

        var token = await db.RefreshTokens
            .Include(t => t.User)
            .FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        if (token is null)
        {
            return Expired();
        }
        User user = token.User;

        // Already used once: someone has a copy. End the family, so both the thief and the owner sign in again.
        if (token.RevokedAt is not null)
        {
            return await ReuseDetectedAsync(token, user, now, ct);
        }
        if (token.ExpiresAt <= now)
        {
            return Expired();
        }
        // An active client swaps about once per access token. A token unused for longer than that plus the
        // inactivity limit belongs to a closed or abandoned client: the Enterprise auto-logout ends it here too.
        int idleMinutes = await sessionPolicy.IdleMinutesAsync(ct);
        if (token.CreatedAt.AddMinutes(options.Value.AccessTokenMinutes + idleMinutes) <= now)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct);
            return Expired();
        }
        if (user.Status != ActiveStatus.Active)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct);
            return Expired();
        }
        // The session began before the last password change (profile or reset link): a stolen copy must not
        // outlive the new password. Checked on the family's first token, because later ones are newer.
        DateTimeOffset sessionStart = await db.RefreshTokens
            .Where(t => t.FamilyId == token.FamilyId)
            .MinAsync(t => t.CreatedAt, ct);
        if (sessionStart < user.PasswordChangedAt)
        {
            await RevokeFamilyAsync(token.FamilyId, now, ct);
            return Expired();
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);

        // Revoke only if still active. Of two parallel refreshes with the same token, only one gets 1 here.
        int claimed = await db.RefreshTokens
            .Where(t => t.RefreshTokenId == token.RefreshTokenId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, (DateTimeOffset?)now), ct);
        if (claimed == 0)
        {
            await tx.RollbackAsync(ct);
            return await ReuseDetectedAsync(token, user, now, ct);
        }

        var next = Issue(user.UserId, token.FamilyId, token.ExpiresAt);
        await db.SaveChangesAsync(ct);                 // inserts the new token, so it gets its id
        token.ReplacedById = next.Row.RefreshTokenId;
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        AccessToken access = jwt.CreateAccessToken(user.UserId, user.Role, user.ZoneId);
        return CommandResult<LoginResponse>.Ok(LoginCommands.ToResponse(user, access, next.RawToken, next.ExpiresAt, idleMinutes));
    }

    /// <summary>
    /// Ends the session the refresh token belongs to (its whole family). Always succeeds,
    /// so the answer never tells whether a token existed.
    /// </summary>
    public async Task<CommandResult<bool>> LogoutAsync(string rawToken, CancellationToken ct)
    {
        byte[] hash = RefreshTokens.Hash(rawToken);
        var token = await db.RefreshTokens.AsNoTracking()
            .Where(t => t.TokenHash == hash)
            .Select(t => new { t.FamilyId, t.UserId, t.User.ZoneId })
            .FirstOrDefaultAsync(ct);

        // Audit only a real logout: a second logout with the same token revokes nothing.
        if (token is not null && await RevokeFamilyAsync(token.FamilyId, clock.GetUtcNow(), ct) > 0)
        {
            audit.Add("Logout", "Session", null, token.ZoneId, AuditStatus.Success, token.UserId);
            await db.SaveChangesAsync(ct);
        }
        return CommandResult<bool>.Ok(true);
    }

    private async Task<CommandResult<LoginResponse>> ReuseDetectedAsync(
        RefreshToken token, User user, DateTimeOffset now, CancellationToken ct)
    {
        await RevokeFamilyAsync(token.FamilyId, now, ct);
        audit.Add("Refresh token reuse", "Session", null, user.ZoneId, AuditStatus.Failed, user.UserId);
        await db.SaveChangesAsync(ct);
        return Expired();
    }

    private Task<int> RevokeFamilyAsync(Guid familyId, DateTimeOffset now, CancellationToken ct) =>
        db.RefreshTokens
            .Where(t => t.FamilyId == familyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, (DateTimeOffset?)now), ct);

    private static CommandResult<LoginResponse> Expired() =>
        CommandResult<LoginResponse>.Unauthorized(SessionExpired);
}