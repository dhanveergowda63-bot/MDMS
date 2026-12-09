using System.Text.Json;
using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Meters;
using Mdms.Contracts.MeterCommands;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.MeterCommands;

public sealed class BulkMeterCommandCommands(
    MdmsDbContext db,
    ICurrentUser user,
    MeterQueries meters,
    BulkMeterCommandQueries queries,
    MeterCommandDispatch dispatch,
    AuditWriter audit,
    TimeProvider clock,
    ILogger<BulkMeterCommandCommands> logger)
{
    public async Task<CommandResult<BulkCommandSummaryDto>> CreateAsync(CreateBulkCommandRequest request, CancellationToken ct)
    {
        bool isEnterprise = user.IsInRole(Roles.Enterprise);
        int? zoneId = isEnterprise ? null : user.ZoneId;
        if (!isEnterprise && (!user.IsInRole(Roles.ZoneAdmin) || zoneId is null))
            return CommandResult<BulkCommandSummaryDto>.Forbidden("An authorized administrator is required.");

        int[] ids = request.MeterIds.Distinct().ToArray();
        if (ids.Any(id => id <= 0))
            return CommandResult<BulkCommandSummaryDto>.Invalid(nameof(request.MeterIds), "Meter IDs must be positive integers.");

        var statuses = await meters.InScope().Where(m => ids.Contains(m.MeterId))
            .Select(m => m.Status).ToListAsync(ct);
        if (statuses.Count != ids.Length)
            return CommandResult<BulkCommandSummaryDto>.Invalid(nameof(request.MeterIds),
                "One or more meters do not exist or are outside your scope.");
        if (statuses.Any(status => status != MeterStatus.Active))
            return CommandResult<BulkCommandSummaryDto>.Invalid(nameof(request.MeterIds), "Select active meters only.");

        int requestedBy = user.UserId;
        var requester = await db.Users.AsNoTracking().Where(u => u.UserId == requestedBy)
            .Select(u => new { u.Name, ZoneName = u.Zone == null ? null : u.Zone.Name })
            .SingleAsync(ct);
        var now = clock.GetUtcNow();
        var bulk = new BulkCommandRequest
        {
            RequestedBy = requestedBy,
            ZoneId = zoneId,
            CommandType = request.CommandType,
            CreatedAt = now,
            Commands = ids.Select(id => new MeterCommand
            {
                MeterId = id,
                CreatedAt = now,
                Status = CommandStatus.Pending,
                Attempts = 0,
            }).ToList(),
        };

        db.BulkCommandRequests.Add(bulk);
        audit.Add("Submit bulk meter command", "BulkCommandRequest", null, zoneId,
            detailsJson: JsonSerializer.Serialize(new { commandType = request.CommandType, meterCount = ids.Length }));
        await db.SaveChangesAsync(ct);

        await dispatch.DispatchAsync(bulk.Commands.Select(c => c.MeterCommandId), ct);

        try
        {
            var summary = await queries.GetSummaryAsync(bulk.BulkCommandRequestId, ct);
            if (summary is not null) return CommandResult<BulkCommandSummaryDto>.Ok(summary);
        }
        catch (Exception ex) when (MeterCommandDispatch.IsDatabaseFailure(ex))
        {
            logger.LogWarning("Could not refresh summary for saved bulk request {RequestId} ({FailureType}).",
                bulk.BulkCommandRequestId, ex.GetType().Name);
        }

        // The commit receipt remains safe to return if the database is unavailable or scope changed after saving.
        return CommandResult<BulkCommandSummaryDto>.Ok(new BulkCommandSummaryDto
        {
            Id = bulk.BulkCommandRequestId,
            CommandType = bulk.CommandType,
            RequestedBy = requester.Name,
            ZoneName = zoneId is null ? null : requester.ZoneName,
            CreatedAt = now,
            Total = ids.Length,
            Waiting = ids.Length,
            Status = "Running",
        });
    }
}
