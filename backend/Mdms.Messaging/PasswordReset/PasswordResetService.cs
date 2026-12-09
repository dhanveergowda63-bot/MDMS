using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.Email;
using Mdms.Security.Passwords;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using System.Globalization;

namespace Mdms.Messaging.PasswordReset;


/// Forgot and reset password: makes single-use links that expire, checks them,
/// and saves the new password. Controllers call this

public sealed class PasswordResetService(
    MdmsDbContext db,
    IPasswordHasher passwordHasher,
    IEmailSender emailSender,
    TimeProvider clock,
    ILogger<PasswordResetService> logger)
{
    public static readonly TimeSpan LinkLifetime = TimeSpan.FromMinutes(30);


    /// Forgot password. If the email belongs to an active user, emails them a new link.
    /// Returns nothing either way, so the caller cannot tell whether the email exists.

    public Task RequestResetAsync(string email, CancellationToken cancellationToken = default) =>
        RequestResetAsync(email, app: null, cancellationToken);

    /// Same, but the link opens the frontend named by app (a key in Email:AppBaseUrls).
    public async Task RequestResetAsync(string email, string? app, CancellationToken cancellationToken = default)
    {
        string normalized = email.Trim().ToLowerInvariant();
        User? user = await db.Users.SingleOrDefaultAsync(u => u.Email == normalized, cancellationToken);
        if (user is null || user.Status != ActiveStatus.Active)
        {
            logger.LogInformation("Password reset requested for an unknown or deactivated account");
            return;
        }

        DateTimeOffset now = clock.GetUtcNow();

        // A new link replaces any older one that is still open.
        await db.PasswordResetTokens
            .Where(t => t.UserId == user.UserId && t.UsedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);

        (string rawToken, byte[] hash) = ResetTokens.Create();
        db.PasswordResetTokens.Add(new PasswordResetToken
        {
            UserId = user.UserId,
            TokenHash = hash,
            CreatedAt = now,
            ExpiresAt = now + LinkLifetime,
        });
        db.AuditLogs.Add(Audit(user, "Request password reset", AuditStatus.Success));
        await db.SaveChangesAsync(cancellationToken);

        await emailSender.SendPasswordResetAsync(user.Email, user.Name, rawToken, LinkLifetime, app, cancellationToken);
        logger.LogInformation("Password reset link sent to user {UserId}", user.UserId);
    }

    /// Checks a link when the reset page opens, before the form is shown
    public async Task<ResetLinkStatus> CheckLinkAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        (ResetLinkStatus status, _) = await FindAsync(rawToken, cancellationToken);
        return status;
    }

    /// Saves the new password if the link is valid and the password follows the rules
    public async Task<ResetPasswordResult> ResetPasswordAsync(
        string rawToken,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        (ResetLinkStatus status, PasswordResetToken? token) = await FindAsync(rawToken, cancellationToken);
        if (status != ResetLinkStatus.Valid || token is null)
        {
            // A known account with an expired or used link: keep the attempt in the audit log.
            if (token is not null)
            {
                db.AuditLogs.Add(Audit(token.User, "Reset password", AuditStatus.Failed));
                await db.SaveChangesAsync(cancellationToken);
            }
            return ResetPasswordResult.LinkProblem(status);
        }

        User user = token.User;
        IReadOnlyList<string> errors = PasswordPolicy.Validate(newPassword, user.Email);
        if (errors.Count > 0)
        {
            return ResetPasswordResult.WeakPassword(errors);
        }

        DateTimeOffset now = clock.GetUtcNow();
        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);

        // Use the link up in one step: "only if nobody used it yet". If two requests arrive at the same moment, only one of them changes the row.
        int claimed = await db.PasswordResetTokens
            .Where(t => t.TokenId == token.TokenId && t.UsedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), cancellationToken);
        if (claimed == 0)
        {
            return ResetPasswordResult.LinkProblem(ResetLinkStatus.Used);
        }

        PasswordHash hash = passwordHasher.Hash(newPassword);
        user.PasswordHash = hash.Hash;
        user.Salt = hash.Salt;
        user.KdfIterations = hash.Iterations;
        user.PasswordChangedAt = now;
        user.FailedLogins = 0;
        user.LockedUntil = null;
        db.AuditLogs.Add(Audit(user, "Reset password", AuditStatus.Success));
        await db.SaveChangesAsync(cancellationToken);

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("Password reset completed for user {UserId}", user.UserId);
        return ResetPasswordResult.Success;
    }

    private async Task<(ResetLinkStatus Status, PasswordResetToken? Token)> FindAsync(
        string rawToken,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return (ResetLinkStatus.Invalid, null);
        }

        byte[] hash = ResetTokens.Hash(rawToken);
        PasswordResetToken? token = await db.PasswordResetTokens
            .Include(t => t.User)
            .SingleOrDefaultAsync(t => t.TokenHash == hash, cancellationToken);

        if (token is null || token.User.Status != ActiveStatus.Active)
        {
            return (ResetLinkStatus.Invalid, null);
        }
        if (token.UsedAt is not null)
        {
            return (ResetLinkStatus.Used, token);
        }
        if (token.ExpiresAt <= clock.GetUtcNow())
        {
            return (ResetLinkStatus.Expired, token);
        }
        return (ResetLinkStatus.Valid, token);
    }

    private AuditLog Audit(User user, string action, string status) => new()
    {
        UserId = user.UserId,
        ZoneId = user.ZoneId,
        LoggedAt = clock.GetUtcNow(),
        ActionType = action,
        ResourceType = "User",
        ResourceId = user.UserId.ToString(CultureInfo.InvariantCulture),
        Status = status,
    };
}