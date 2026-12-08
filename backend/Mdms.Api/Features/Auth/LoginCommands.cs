using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Contracts.Auth;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Login;
using Mdms.Security.Passwords;
using Mdms.Security.Tokens;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Auth;

/// <summary>
/// Checks email and password, applies the lockout policy and issues the JWT.
/// Every attempt is written to the audit log. The brief asks for a clear reason on failure
/// (unknown email, deactivated, locked, wrong password), so each failure says why.
/// </summary>
public sealed class LoginCommands(
    MdmsDbContext db,
    IPasswordHasher hasher,
    LoginLockoutPolicy lockout,
    IJwtTokenService jwt,
    AuditWriter audit,
    RefreshTokenCommands refreshTokens,
    SessionPolicy sessionPolicy)
{
    public async Task<CommandResult<LoginResponse>> LoginAsync(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == email, ct);

        if (user is null)
        {
            // Same hashing work as a real check, so the response time does not give the answer away.
            hasher.VerifyAgainstDummy(request.Password);
            audit.Add("Login", "Session", null, null, AuditStatus.Failed);
            await db.SaveChangesAsync(ct);
            return CommandResult<LoginResponse>.Unauthorized("No account uses this email address.");
        }

        if (user.Status != ActiveStatus.Active)
        {
            audit.Add("Login", "Session", null, user.ZoneId, AuditStatus.Failed, user.UserId);
            await db.SaveChangesAsync(ct);
            return CommandResult<LoginResponse>.Unauthorized("This account is deactivated. Contact your administrator.");
        }

        var lockoutState = new LockoutState(user.FailedLogins, user.LockedUntil);
        if (lockout.IsLocked(lockoutState))
        {
            audit.Add("Login", "Session", null, user.ZoneId, AuditStatus.Failed, user.UserId);
            await db.SaveChangesAsync(ct);
            return CommandResult<LoginResponse>.Unauthorized(
                $"Too many failed attempts. Try again in {MinutesLeft(user.LockedUntil)} min.");
        }

        var passwordHash = new PasswordHash(user.PasswordHash, user.Salt, user.KdfIterations);
        if (!hasher.Verify(request.Password, passwordHash))
        {
            var failedState = lockout.RegisterFailure(lockoutState);
            user.FailedLogins = failedState.FailedLogins;
            user.LockedUntil = failedState.LockedUntil;
            audit.Add("Login", "Session", null, user.ZoneId, AuditStatus.Failed, user.UserId);
            await db.SaveChangesAsync(ct);
            int attemptsLeft = LoginLockoutPolicy.MaxFailedAttempts - failedState.FailedLogins;
            return CommandResult<LoginResponse>.Unauthorized(failedState.LockedUntil is null && attemptsLeft > 0
                ? $"The password is incorrect. {attemptsLeft} attempt(s) left before the account is locked."
                : $"The password is incorrect. The account is locked for {MinutesLeft(failedState.LockedUntil)} min.");
        }

        user.FailedLogins = 0;
        user.LockedUntil = null;
        user.LastLoginAt = DateTimeOffset.UtcNow;
        audit.Add("Login", "Session", null, user.ZoneId, AuditStatus.Success, user.UserId);
        // A new login starts a new token family. Issued before saving, so it is stored in the same SaveChanges.
        var refresh = refreshTokens.Issue(user.UserId, Guid.NewGuid());
        await db.SaveChangesAsync(ct);

        var token = jwt.CreateAccessToken(user.UserId, user.Role, user.ZoneId);
        int idleMinutes = await sessionPolicy.IdleMinutesAsync(ct);
        return CommandResult<LoginResponse>.Ok(ToResponse(user, token, refresh.RawToken, refresh.ExpiresAt, idleMinutes));
    }

    private static int MinutesLeft(DateTimeOffset? until) =>
        until is DateTimeOffset end ? Math.Max(1, (int)Math.Ceiling((end - DateTimeOffset.UtcNow).TotalMinutes)) : 1;

    /// <summary>The answer to a login and to a refresh: both hand out a new token pair.</summary>
    internal static LoginResponse ToResponse(
        User user, AccessToken access, string refreshToken, DateTimeOffset refreshExpiresAt, int idleMinutes) => new()
    {
        Token = access.Token,
        ExpiresAt = access.ExpiresAt,
        RefreshToken = refreshToken,
        RefreshExpiresAt = refreshExpiresAt,
        IdleTimeoutMinutes = idleMinutes,
        User = new LoginUserDto
        {
            Id = user.UserId,
            Name = user.Name,
            Email = user.Email,
            Role = user.Role,
            ZoneId = user.ZoneId,
        },
    };
}
