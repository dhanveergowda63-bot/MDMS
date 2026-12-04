using Mdms.Messaging.PasswordReset;
using System.Security.Cryptography;
using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Mdms.Security.Passwords;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Users;

/// <summary>
/// Adds, edits and (de)activates user accounts, with an audit entry for each change.
/// A zone admin manages customers of their zone; the enterprise also manages zone admins,
/// never enterprise accounts. Scope comes from UserQueries.Project().
/// </summary>
public sealed class UserManagementCommands(
    MdmsDbContext db, UserQueries queries, ICurrentUser user, IPasswordHasher hasher, AuditWriter audit,
    IServiceProvider services, ILogger<UserManagementCommands> logger)
{
    /// <summary>A customer in the caller's zone, with a random password nobody knows (set through email).</summary>
    public async Task<CommandResult<UserDto>> CreateCustomerAsync(CreateCustomerRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(x => x.Email == email, ct))
        {
            return CommandResult<UserDto>.Conflict($"A user with the email {email} already exists.");
        }

        var hash = hasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var customer = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Phone = request.Phone.Trim(),
            Role = RoleValues.Customer,
            ZoneId = user.RequireZoneId(),
            Status = ActiveStatus.Active,
            PasswordHash = hash.Hash,
            Salt = hash.Salt,
            KdfIterations = hash.Iterations,
        };

        db.Users.Add(customer);
        await db.SaveChangesAsync(ct);

        // After the first save: the audit entry needs the new user id.
        audit.Add("Add customer", "User", customer.UserId, customer.ZoneId);
        await db.SaveChangesAsync(ct);
        // The new customer chooses their own password from the emailed link.
        await SendSetupEmailAsync(customer.Email, ct);
        return CommandResult<UserDto>.Ok((await queries.GetAsync(customer.UserId, ct))!);
    }

    public async Task<CommandResult<UserDto>> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct)
    {
        var roles = ManageableRoles();
        var target = await queries.Project()
            .Where(u => u.Id == id && roles.Contains(u.Role))
            .Select(u => new { u.Role, u.ZoneId })
            .FirstOrDefaultAsync(ct);
        if (target is null)
        {
            return CommandResult<UserDto>.NotFound();
        }

        var email = request.Email.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email && u.UserId != id, ct))
        {
            return CommandResult<UserDto>.Conflict($"A user with the email {email} already exists.");
        }

        var entity = await db.Users.FirstAsync(u => u.UserId == id, ct);
        entity.Name = request.Name.Trim();
        entity.Email = email;
        entity.Phone = request.Phone.Trim();
        audit.Add($"Update {RoleNoun(target.Role)}", "User", id, target.ZoneId);
        await db.SaveChangesAsync(ct);

        return CommandResult<UserDto>.Ok((await queries.GetAsync(id, ct))!);
    }

    /// <summary>The number of users changed; NotFound (and nothing changed) when any id is out of scope.</summary>
    public async Task<CommandResult<int>> ChangeStatusAsync(ChangeCustomerStatusRequest request, CancellationToken ct)
    {
        var ids = request.UserIds.Distinct().ToList();
        var roles = ManageableRoles();

        var targets = await queries.Project()
            .Where(u => ids.Contains(u.Id) && roles.Contains(u.Role))
            .Select(u => new { u.Id, u.ZoneId, u.Role })
            .ToListAsync(ct);
        if (targets.Count != ids.Count)
        {
            return CommandResult<int>.NotFound();
        }

        DateTimeOffset? deactivatedAt = request.Status == ActiveStatus.Deactivated ? DateTimeOffset.UtcNow : null;

        int updated = await db.Users
            .Where(u => ids.Contains(u.UserId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.Status, request.Status)
                .SetProperty(u => u.DeactivatedAt, deactivatedAt), ct);
        string verb = request.Status == ActiveStatus.Active ? "Activate" : "Deactivate";
        foreach (var t in targets)
        {
            audit.Add($"{verb} {RoleNoun(t.Role)}", "User", t.Id, t.ZoneId);
        }
        await db.SaveChangesAsync(ct);
        return CommandResult<int>.Ok(updated);
    }

    private string[] ManageableRoles() =>
        user.IsInRole(Roles.Enterprise) ? [RoleValues.Customer, RoleValues.ZoneAdmin] : [RoleValues.Customer];

    private static string RoleNoun(string role) => role == RoleValues.ZoneAdmin ? "zone admin" : "customer";
    // Emails a single-use "choose your password" link. A failed email never undoes the new
    // account: the customer can still use Forgot password.
    private async Task SendSetupEmailAsync(string email, CancellationToken ct)
    {
        var resets = services.GetService<PasswordResetService>();
        if (resets is null)
        {
            logger.LogWarning("Email is not configured; the new customer must use Forgot password.");
            return;
        }

        try
        {
            await resets.RequestResetAsync(email, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not send the password setup email to the new customer.");
        }
    }
}
