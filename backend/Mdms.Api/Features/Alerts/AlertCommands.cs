using System.Data;
using System.Text.Json.Nodes;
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
    public Task<CommandResult<AlertAcknowledgementDto>> AcknowledgeAsync(
        int alertId, AcknowledgeAlertRequest? request, CancellationToken ct) =>
        ChangeStatusAsync(alertId, AlertStatus.Acknowledged, request?.Note, ct);

    public Task<CommandResult<AlertAcknowledgementDto>> ResolveAsync(
        int alertId, ResolveAlertRequest request, CancellationToken ct) =>
        ChangeStatusAsync(alertId, AlertStatus.Resolved, request.Note, ct);

    private async Task<CommandResult<AlertAcknowledgementDto>> ChangeStatusAsync(
        int alertId, string targetStatus, string? note, CancellationToken ct)
    {
        if (!user.IsAuthenticated)
            return CommandResult<AlertAcknowledgementDto>.Unauthorized("Authentication is required.");

        bool resolving = targetStatus == AlertStatus.Resolved;
        int actorId;
        IQueryable<Alert> alert;
        try
        {
            if (!user.IsInRole(Roles.Enterprise) && !user.IsInRole(Roles.ZoneAdmin))
                return CommandResult<AlertAcknowledgementDto>.Forbidden(resolving
                    ? "Only administrators can resolve alerts."
                    : "Only administrators can acknowledge alerts.");

            actorId = user.UserId;
            alert = queries.InScope().Where(a => a.AlertId == alertId);
        }
        catch (UnauthorizedAccessException)
        {
            return CommandResult<AlertAcknowledgementDto>.Forbidden("Valid administrator claims are required.");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.ReadCommitted, ct);

        // Each update names a single source status so the audit records the state it actually replaced.
        // PostgreSQL rechecks that predicate after a concurrent updater releases the row.
        string previousStatus = AlertStatus.Open;
        int updated = await TryChangeStatusAsync(previousStatus);
        if (updated == 0 && resolving)
        {
            previousStatus = AlertStatus.Acknowledged;
            updated = await TryChangeStatusAsync(previousStatus);
        }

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
            return result.Status == targetStatus
                ? CommandResult<AlertAcknowledgementDto>.Ok(result)
                : CommandResult<AlertAcknowledgementDto>.Conflict(resolving
                    ? "Only open or acknowledged alerts can be resolved."
                    : "Only open alerts can be acknowledged.");
        }

        var details = new JsonObject
        {
            ["meterId"] = result.MeterId,
            ["previousStatus"] = previousStatus,
            ["newStatus"] = targetStatus,
            ["note"] = result.StatusChangeNote,
        };
        if (resolving)
            details["resolvedAt"] = JsonValue.Create(result.ResolvedAt);

        audit.Add(resolving ? "Resolve alert" : "Acknowledge alert", "Alert", result.Id, result.ZoneId,
            detailsJson: details.ToJsonString());
        await db.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);
        return CommandResult<AlertAcknowledgementDto>.Ok(result);

        Task<int> TryChangeStatusAsync(string fromStatus)
        {
            var changedAt = clock.GetUtcNow();
            DateTimeOffset? resolvedAt = resolving ? changedAt : null;
            return alert.Where(a => a.Status == fromStatus)
                .ExecuteUpdateAsync(set => set
                    .SetProperty(a => a.Status, targetStatus)
                    .SetProperty(a => a.StatusChangedBy, (int?)actorId)
                    .SetProperty(a => a.StatusChangedAt, (DateTimeOffset?)changedAt)
                    .SetProperty(a => a.StatusChangeNote, note)
                    .SetProperty(a => a.ResolvedAt, resolvedAt), ct);
        }
    }
}
