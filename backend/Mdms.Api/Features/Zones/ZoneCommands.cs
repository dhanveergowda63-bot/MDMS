using System.Security.Cryptography;
using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Settings;
using Mdms.Contracts.Zones;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.PasswordReset;
using Mdms.Security.Passwords;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Mdms.Api.Features.Zones;

/// <summary>
/// Adds, edits and (de)activates zones (enterprise only), with an audit entry for each change.
/// A new zone comes with its zone admin account and a zone_settings row with default thresholds.
/// </summary>
public sealed class ZoneCommands(
    MdmsDbContext db,
    ZoneQueries queries,
    SettingsQueries settings,
    IPasswordHasher hasher,
    AuditWriter audit,
    IServiceProvider services,
    ILogger<ZoneCommands> logger)
{
    public async Task<CommandResult<ZoneDto>> CreateAsync(CreateZoneRequest request, CancellationToken ct)
    {
        string name = request.Name.Trim();
        if (await NameTakenAsync(name, null, ct))
        {
            return CommandResult<ZoneDto>.Conflict($"A zone named {name} already exists.");
        }

        string email = request.AdminEmail.Trim().ToLowerInvariant();
        if (await db.Users.AnyAsync(u => u.Email == email, ct))
        {
            return CommandResult<ZoneDto>.Conflict($"A user with the email {email} already exists.");
        }

        var channels = (await settings.GetEnterpriseAsync(ct))?.NotificationDefaults;
        var hash = hasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var admin = new User
        {
            Name = request.AdminName.Trim(),
            Email = email,
            Phone = request.AdminPhone.Trim(),
            Role = RoleValues.ZoneAdmin,
            Status = ActiveStatus.Active,
            PasswordHash = hash.Hash,
            Salt = hash.Salt,
            KdfIterations = hash.Iterations,
        };
        var zone = new Zone
        {
            Name = name,
            Status = ActiveStatus.Active,
            // Defaults in the range of the seeded zones; the zone admin tunes them in Settings.
            Settings = new ZoneSettings
            {
                HighConsumptionKwh = 35,
                LowConsumptionKwh = 2,
                AbnormalReadingsPerDay = 5,
                InactiveMeterHours = 48,
                NotifyEmail = channels?.Email ?? true,
                NotifySms = channels?.Sms ?? false,
                NotifyInApp = true,
            },
            Users = [admin],
        };
        Apply(zone, request);

        // One save: zone, settings and admin are created together or not at all.
        db.Zones.Add(zone);
        await db.SaveChangesAsync(ct);

        audit.Add("Add zone", "Zone", zone.ZoneId, zone.ZoneId);
        audit.Add("Add zone admin", "User", admin.UserId, zone.ZoneId);
        await db.SaveChangesAsync(ct);

        await SendSetupEmailAsync(email, ct);
        return CommandResult<ZoneDto>.Ok((await queries.GetAsync(zone.ZoneId, ct))!);
    }

    public async Task<CommandResult<ZoneDto>> UpdateAsync(int id, ZoneDetailsRequest request, CancellationToken ct)
    {
        var zone = await db.Zones.FirstOrDefaultAsync(z => z.ZoneId == id, ct);
        if (zone is null)
        {
            return CommandResult<ZoneDto>.NotFound();
        }

        string name = request.Name.Trim();
        if (await NameTakenAsync(name, id, ct))
        {
            return CommandResult<ZoneDto>.Conflict($"A zone named {name} already exists.");
        }

        zone.Name = name;
        Apply(zone, request);
        audit.Add("Update zone", "Zone", id, id);
        await db.SaveChangesAsync(ct);

        return CommandResult<ZoneDto>.Ok((await queries.GetAsync(id, ct))!);
    }

    public async Task<CommandResult<int>> DeleteAsync(int id, CancellationToken ct)
    {
        // Keep all existing FK restrictions, including settings, accounts and audit history.
        // The database checks references atomically, including records added concurrently.
        await using var transaction = await db.Database.BeginTransactionAsync(ct);
        try
        {
            int deleted = await db.Zones.Where(z => z.ZoneId == id).ExecuteDeleteAsync(ct);
            if (deleted == 0) return CommandResult<int>.NotFound();

            audit.Add("Delete zone", "Zone", id, zoneId: null);
            await db.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
            return CommandResult<int>.Ok(deleted);
        }
        catch (PostgresException ex) when (ex.SqlState == PostgresErrorCodes.ForeignKeyViolation)
        {
            return CommandResult<int>.Conflict("This zone has linked records. Deactivate the zone to remove it from the map.");
        }
    }

    /// <summary>The number of zones changed; NotFound (and nothing changed) when any id is not a zone.</summary>
    public async Task<CommandResult<int>> ChangeStatusAsync(ChangeZoneStatusRequest request, CancellationToken ct)
    {
        var ids = request.ZoneIds.Distinct().ToList();
        if (await db.Zones.CountAsync(z => ids.Contains(z.ZoneId), ct) != ids.Count)
        {
            return CommandResult<int>.NotFound();
        }

        DateTimeOffset? deactivatedAt = request.Status == ActiveStatus.Deactivated ? DateTimeOffset.UtcNow : null;
        int updated = await db.Zones
            .Where(z => ids.Contains(z.ZoneId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(z => z.Status, request.Status)
                .SetProperty(z => z.DeactivatedAt, deactivatedAt), ct);

        string verb = request.Status == ActiveStatus.Active ? "Activate" : "Deactivate";
        foreach (int id in ids)
        {
            audit.Add($"{verb} zone", "Zone", id, id);
        }
        await db.SaveChangesAsync(ct);
        return CommandResult<int>.Ok(updated);
    }

    /// <summary>
    /// Deletes a deactivated zone that has no meters and no customers, together with its settings
    /// and zone admin accounts. Audit entries stay; their link to the zone and the deleted admins is cleared.
    /// </summary>
    public async Task<CommandResult<bool>> DeleteAsync(int id, CancellationToken ct)
    {
        var zone = await db.Zones.AsNoTracking().FirstOrDefaultAsync(z => z.ZoneId == id, ct);
        if (zone is null)
        {
            return CommandResult<bool>.NotFound();
        }
        if (zone.Status != ActiveStatus.Deactivated)
        {
            return CommandResult<bool>.Conflict("Deactivate the zone before deleting it.");
        }

        // Meters carry readings and bills; deleting them with the zone would lose history.
        int meters = await db.Meters.CountAsync(m => m.ZoneId == id, ct);
        int customers = await db.Users.CountAsync(u => u.ZoneId == id && u.Role == RoleValues.Customer, ct);
        if (meters > 0 || customers > 0)
        {
            return CommandResult<bool>.Conflict(
                $"The zone still has {meters} meter(s) and {customers} customer(s). Only an empty zone can be deleted.");
        }

        var adminIds = await db.Users.Where(u => u.ZoneId == id).Select(u => u.UserId).ToListAsync(ct);

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        await db.AuditLogs.Where(a => a.ZoneId == id)
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.ZoneId, (int?)null), ct);
        await db.AuditLogs.Where(a => a.UserId != null && adminIds.Contains(a.UserId.Value))
            .ExecuteUpdateAsync(s => s.SetProperty(a => a.UserId, (int?)null), ct);
        await db.Notifications.Where(n => adminIds.Contains(n.UserId)).ExecuteDeleteAsync(ct);
        await db.PasswordResetTokens.Where(t => adminIds.Contains(t.UserId)).ExecuteDeleteAsync(ct);
        // password_history goes with the user (cascade).
        await db.Users.Where(u => u.ZoneId == id).ExecuteDeleteAsync(ct);
        await db.ZoneSettings.Where(s => s.ZoneId == id).ExecuteDeleteAsync(ct);
        await db.Zones.Where(z => z.ZoneId == id).ExecuteDeleteAsync(ct);

        audit.Add($"Delete zone {zone.Name}", "Zone", id, null);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return CommandResult<bool>.Ok(true);
    }

    private static void Apply(Zone zone, ZoneDetailsRequest request)
    {
        zone.Location = request.Location.Trim();
        zone.Pincode = request.Pincode;
        zone.Description = request.Description.Trim();
        zone.Latitude = request.Latitude!.Value;
        zone.Longitude = request.Longitude!.Value;
    }

    // The unique index is case-sensitive; "North" and "north" would still confuse people.
    private Task<bool> NameTakenAsync(string name, int? exceptId, CancellationToken ct)
    {
        string lower = name.ToLower();
        return db.Zones.AnyAsync(z => z.Name.ToLower() == lower && z.ZoneId != exceptId, ct);
    }

    /// <summary>
    /// The new admin sets a password through the reset link. Best effort: the zone is already saved,
    /// and the link can be requested again from "Forgot password".
    /// </summary>
    private async Task SendSetupEmailAsync(string email, CancellationToken ct)
    {
        var resets = services.GetService<PasswordResetService>();
        if (resets is null)
        {
            logger.LogWarning("Email is not configured; the new zone admin must use Forgot password.");
            return;
        }

        try
        {
            await resets.RequestResetAsync(email, ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "Could not send the password setup email to the new zone admin.");
        }
    }
}
