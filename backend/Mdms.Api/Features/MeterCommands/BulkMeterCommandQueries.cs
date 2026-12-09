using Mdms.Contracts.MeterCommands;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.MeterCommands;

public sealed class BulkMeterCommandQueries(MdmsDbContext db, ICurrentUser user)
{
    public async Task<BulkCommandSummaryDto?> GetSummaryAsync(int id, CancellationToken ct)
    {
        var summary = await InScope(id)
            .Select(r => new BulkCommandSummaryDto
            {
                Id = r.BulkCommandRequestId,
                CommandType = r.CommandType,
                RequestedBy = r.RequestedByUser.Name,
                ZoneName = r.Zone == null ? null : r.Zone.Name,
                CreatedAt = r.CreatedAt,
                Total = r.Commands.Count,
                Waiting = r.Commands.Count(c => c.Status == CommandStatus.Pending ||
                    c.Status == CommandStatus.Queued || c.Status == CommandStatus.Processing),
                Succeeded = r.Commands.Count(c => c.Status == CommandStatus.Succeeded),
                Failed = r.Commands.Count(c => c.Status == CommandStatus.Failed),
            })
            .SingleOrDefaultAsync(ct);
        return summary is null ? null : summary with { Status = summary.Waiting > 0 ? "Running" : "Completed" };
    }

    public Task<MeterCommandDto[]?> GetCommandsAsync(int id, CancellationToken ct) =>
        InScope(id)
            .Select(r => r.Commands.OrderBy(c => c.MeterCommandId)
                .Select(c => new MeterCommandDto
                {
                    Id = c.MeterCommandId,
                    MeterId = c.MeterId,
                    MeterNumber = c.Meter.MeterNumber,
                    Status = c.Status,
                    Result = c.Result,
                    Attempts = c.Attempts,
                    CompletedAt = c.CompletedAt,
                })
                .ToArray())
            .SingleOrDefaultAsync(ct);

    private IQueryable<BulkCommandRequest> InScope(int id)
    {
        var requests = db.BulkCommandRequests.AsNoTracking().Where(r => r.BulkCommandRequestId == id);
        if (user.IsInRole(Roles.Enterprise)) return requests;
        if (user.IsInRole(Roles.ZoneAdmin) && user.ZoneId is int zoneId)
            return requests.Where(r => r.ZoneId == zoneId && !r.Commands.Any(c => c.Meter.ZoneId != zoneId));

        return requests.Where(_ => false);
    }
}
