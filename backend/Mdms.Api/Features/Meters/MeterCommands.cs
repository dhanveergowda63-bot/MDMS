using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Users;
using Mdms.Contracts.Meters;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Meters;

/// <summary>
/// Adds, edits and (de)activates meters, with an audit entry for each change.
/// Scope comes from MeterQueries/UserQueries.Project(): a zone admin only reaches their zone.
/// </summary>
public sealed class MeterCommands(MdmsDbContext db, MeterQueries queries, UserQueries users, AuditWriter audit, TimeProvider clock)
{
    public async Task<CommandResult<MeterDto>> CreateAsync(CreateMeterRequest request, CancellationToken ct)
    {
        var owner = await users.Project().FirstOrDefaultAsync(u => u.Id == request.OwnerId, ct);
        if (owner is null || owner.Role != RoleValues.Customer || owner.Status != ActiveStatus.Active)
        {
            return CommandResult<MeterDto>.Invalid(nameof(request.OwnerId), "Choose an active customer of your zone.");
        }

        if (request.InstalledOn > TodayIst())
        {
            return CommandResult<MeterDto>.Invalid(nameof(request.InstalledOn), "Installation date cannot be in the future.");
        }

        var number = request.MeterNumber.Trim().ToUpperInvariant();
        if (await db.Meters.AnyAsync(m => m.MeterNumber == number, ct))
        {
            return CommandResult<MeterDto>.Conflict($"Meter {number} already exists.");
        }

        var meter = new Meter
        {
            MeterNumber = number,
            OwnerId = owner.Id,
            ZoneId = owner.ZoneId!.Value,
            Address = request.Address.Trim(),
            TariffCategory = request.TariffCategory,
            InstalledOn = request.InstalledOn!.Value,
            Latitude = request.Latitude,
            Longitude = request.Longitude,
            Status = MeterStatus.Active,
            ActivatedAt = clock.GetUtcNow(),
        };
        db.Meters.Add(meter);
        audit.Add("Add meter", "Meter", number, owner.ZoneId);
        await db.SaveChangesAsync(ct);

        return CommandResult<MeterDto>.Ok((await queries.GetAsync(meter.MeterId, ct))!);
    }

    /// <summary>The number of meters changed; NotFound (and nothing changed) when any id is out of scope.</summary>
    public async Task<CommandResult<int>> ChangeStatusAsync(ChangeMeterStatusRequest request, CancellationToken ct)
    {
        var ids = request.MeterIds.Distinct().ToList();

        var meters = await queries.Project()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.MeterNumber, m.ZoneId })
            .ToListAsync(ct);
        if (meters.Count != ids.Count)
        {
            return CommandResult<int>.NotFound();
        }

        var now = clock.GetUtcNow();
        bool activating = request.Status == MeterStatus.Active;
        DateTimeOffset? deactivatedAt = request.Status == MeterStatus.Deactivated ? now : null;

        int updated = await db.Meters
            .Where(m => ids.Contains(m.MeterId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Status, request.Status)
                .SetProperty(m => m.ActivatedAt, m => activating && m.Status != MeterStatus.Active ? now : m.ActivatedAt)
                .SetProperty(m => m.DeactivatedAt, deactivatedAt), ct);
        string action = activating ? "Activate meter" : "Deactivate meter";
        foreach (var m in meters)
        {
            audit.Add(action, "Meter", m.MeterNumber, m.ZoneId);
        }
        await db.SaveChangesAsync(ct);
        return CommandResult<int>.Ok(updated);
    }

    public async Task<CommandResult<MeterDto>> UpdateAsync(int id, UpdateMeterRequest request, CancellationToken ct)
    {
        if (!await queries.Project().AnyAsync(m => m.Id == id, ct))
        {
            return CommandResult<MeterDto>.NotFound();
        }
        var meter = await db.Meters.FirstAsync(m => m.MeterId == id, ct);
        var owner = await users.Project().FirstOrDefaultAsync(u => u.Id == request.OwnerId, ct);
        bool sameOwner = request.OwnerId == meter.OwnerId;
        // A meter never leaves its zone, also when the enterprise edits it.
        if (owner is null || owner.Role != RoleValues.Customer || owner.ZoneId != meter.ZoneId
            || !sameOwner && owner.Status != ActiveStatus.Active)
        {
            return CommandResult<MeterDto>.Invalid(nameof(request.OwnerId), "Choose an active customer of the meter's zone.");
        }

        if (request.InstalledOn > TodayIst())
        {
            return CommandResult<MeterDto>.Invalid(nameof(request.InstalledOn), "Installation date cannot be in the future.");
        }

        meter.OwnerId = owner.Id;
        meter.Address = request.Address.Trim();
        meter.TariffCategory = request.TariffCategory;
        meter.InstalledOn = request.InstalledOn!.Value;
        meter.Latitude = request.Latitude;
        meter.Longitude = request.Longitude;
        audit.Add("Update meter", "Meter", meter.MeterNumber, meter.ZoneId);
        await db.SaveChangesAsync(ct);

        return CommandResult<MeterDto>.Ok((await queries.GetAsync(id, ct))!);
    }

    private DateOnly TodayIst() =>
        DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromHours(5.5)).DateTime);
}
