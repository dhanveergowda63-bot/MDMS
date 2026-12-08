using System.Data;
using System.Text.Json;
using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Contracts.Alerts;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Alerts;

public sealed class AlertCommands(MdmsDbContext db, AlertQueries queries, ICurrentUser user, AuditWriter audit, TimeProvider clock)
{
    public async Task<CommandResult<AlertAcknowledgementDto>> AcknowledgeAsync(
        int alertId, AcknowledgeAlertRequest? request, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
            return CommandResult<AlertAcknowledgementDto>.Unauthorized("Authentication is required.");

        int actorId;
        IQueryable<Alert> alert;
        try
        {
            if (!user.IsInRole(Roles.Enterprise) && !user.IsInRole(Roles.ZoneAdmin))
                return CommandResult<AlertAcknowledgementDto>.Forbidden("Only administrators can acknowledge alerts.");

            actorId = user.UserId;
            alert = queries.InScope().Where(a => a.AlertId == alertId);
        }
        catch (UnauthorizedAccessException)
        {
            return CommandResult<AlertAcknowledgementDto>.Forbidden("Valid administrator claims are required.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);
        var changedAt = clock.GetUtcNow();
        var note = request?.Note;

        // PostgreSQL rechecks the Open predicate after a concurrent updater releases the row.
        int updated = await alert.Where(a => a.Status == AlertStatus.Open)
            .ExecuteUpdateAsync(set => set
                .SetProperty(a => a.Status, AlertStatus.Acknowledged)
                .SetProperty(a => a.StatusChangedBy, (int?)actorId)
                .SetProperty(a => a.StatusChangedAt, (DateTimeOffset?)changedAt)
                .SetProperty(a => a.StatusChangeNote, note), ct);

        var result = await alert.Select(a => new AlertAcknowledgementDto
        {
            Id = a.AlertId,
            MeterId = a.MeterId,
            ZoneId = a.Meter.ZoneId,
            Status = a.Status,
            StatusChangedBy = a.StatusChangedBy,
            StatusChangedAt = a.StatusChangedAt,
            StatusChangeNote = a.StatusChangeNote,
            ResolvedAt = a.ResolvedAt,
        }).SingleOrDefaultAsync(ct);

        if (result is null)
            return CommandResult<AlertAcknowledgementDto>.NotFound();

        if (updated == 0)
        {
            return result.Status == AlertStatus.Acknowledged
                ? CommandResult<AlertAcknowledgementDto>.Ok(result)
                : CommandResult<AlertAcknowledgementDto>.Conflict("Only open alerts can be acknowledged.");
        }

        audit.Add("Acknowledge alert", "Alert", result.Id, result.ZoneId, detailsJson: JsonSerializer.Serialize(new
        {
            meterId = result.MeterId,
            previousStatus = AlertStatus.Open,
            newStatus = AlertStatus.Acknowledged,
            note = result.StatusChangeNote,
        }));
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return CommandResult<AlertAcknowledgementDto>.Ok(result);
    }
}
