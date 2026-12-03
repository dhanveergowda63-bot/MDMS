using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Users;
using Mdms.Contracts.Profile;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Passwords;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Profile;

/// <summary>Saves the caller's own details and password, with an audit entry for each change.</summary>
public sealed class ProfileCommands(MdmsDbContext db, UserQueries users, IPasswordHasher hasher, AuditWriter audit)
{
    public async Task<CommandResult<UserDto>> UpdateAsync(int userId, UpdateProfileRequest request, CancellationToken ct)
    {
        var entity = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (entity is null)
        {
            return CommandResult<UserDto>.NotFound();
        }

        entity.Name = request.Name.Trim();
        entity.Phone = request.Phone.Trim();
        audit.Add("Update profile", "User", entity.UserId, entity.ZoneId);
        await db.SaveChangesAsync(ct);

        var profile = await users.GetAsync(userId, ct);
        return profile is null ? CommandResult<UserDto>.NotFound() : CommandResult<UserDto>.Ok(profile);
    }

    public async Task<CommandResult<bool>> ChangePasswordAsync(int userId, ChangePasswordRequest request, CancellationToken ct)
    {
        var entity = await db.Users.FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (entity is null)
        {
            return CommandResult<bool>.NotFound();
        }

        var stored = new PasswordHash(entity.PasswordHash, entity.Salt, entity.KdfIterations);
        if (!hasher.Verify(request.CurrentPassword, stored))
        {
            audit.Add("Change password", "User", entity.UserId, entity.ZoneId, AuditStatus.Failed);
            await db.SaveChangesAsync(ct);
            return CommandResult<bool>.Invalid(nameof(request.CurrentPassword), "The current password is incorrect.");
        }

        if (hasher.Verify(request.NewPassword, stored))
        {
            return CommandResult<bool>.Invalid(nameof(request.NewPassword), "The new password must be different from the current one.");
        }

        var errors = PasswordPolicy.Validate(request.NewPassword, entity.Email);
        if (errors.Count > 0)
        {
            return CommandResult<bool>.Invalid(nameof(request.NewPassword), [.. errors]);
        }

        var hash = hasher.Hash(request.NewPassword);
        entity.PasswordHash = hash.Hash;
        entity.Salt = hash.Salt;
        entity.KdfIterations = hash.Iterations;
        entity.PasswordChangedAt = DateTimeOffset.UtcNow;
        audit.Add("Change password", "User", entity.UserId, entity.ZoneId);
        await db.SaveChangesAsync(ct);

        return CommandResult<bool>.Ok(true);
    }
}
