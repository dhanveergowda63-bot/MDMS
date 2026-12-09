using Mdms.Contracts.Common;
using Mdms.Contracts.Alerts;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;
using Mdms.Data.Entities;
using Mdms.Security.CurrentUser;
using Mdms.Security.Authorization;
using Mdms.Api.Common;

namespace Mdms.Api.Features.Alerts;

public sealed class AlertQueries(MdmsDbContext db, ICurrentUser user)
{
    private static readonly SortMap<AlertDto> Sorts = new()
    {
        ["id"] = a => a.Id,
        ["meterNumber"] = a => a.MeterNumber,
        ["type"] = a => a.Type,
        ["severity"] = a => a.Severity,
        ["status"] = a => a.Status,
        ["zoneName"] = a => a.ZoneName,
        ["createdAt"] = a => a.CreatedAt
    };
    internal IQueryable<Alert> InScope()
    {
        IQueryable<Alert> alerts = db.Alerts.AsNoTracking();

        if (user.IsInRole(Roles.ZoneAdmin))
        {
            int zoneId = user.RequireZoneId();
            alerts = alerts.Where(a => a.Meter.ZoneId == zoneId);
        }
        else if (user.IsInRole(Roles.Customer))
        {
            int userId = user.UserId;
            alerts = alerts.Where(a => a.Meter.OwnerId == userId);
        }

        return alerts;
    }

    internal IQueryable<Alert> Unresolved() =>
        InScope().Where(a => a.Status == AlertStatus.Open || a.Status == AlertStatus.Acknowledged);

    internal IQueryable<Alert> UnresolvedCritical() => Unresolved().Where(a => a.Severity == AlertSeverity.Critical);

    public IQueryable<AlertDto> Project() => Project(InScope());

    internal IQueryable<AlertDto> Project(IQueryable<Alert> source)
    {
        bool isAdministrator = user.IsInRole(Roles.Enterprise) || user.IsInRole(Roles.ZoneAdmin);
        return source.Select(a => new AlertDto
        {
            Id = a.AlertId,
            MeterId = a.MeterId,
            MeterNumber = a.Meter.MeterNumber,
            Type = a.Type,
            Severity = a.Severity,
            Status = a.Status,
            Message = a.Message,
            CreatedAt = a.CreatedAt,
            ResolvedAt = a.ResolvedAt,
            StatusChangedBy = isAdministrator ? a.StatusChangedBy : null,
            StatusChangedAt = isAdministrator ? a.StatusChangedAt : null,
            StatusChangeNote = isAdministrator ? a.StatusChangeNote : null,
            ZoneId = a.Meter.ZoneId,
            ZoneName = a.Meter.Zone.Name,
            ObservedValue = a.ObservedValue,
            Threshold = a.Threshold,
        });
    }

    public async Task<PagedResult<AlertDto>> ListAsync(AlertListQuery q, CancellationToken ct)
    {
        var query = Project(q.Unresolved == true ? Unresolved() : InScope());

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            string search = q.Search.Trim().ToLower();
            query = query.Where(a => a.MeterNumber.ToLower().Contains(search) || a.Type.ToLower().Contains(search));
        }
        if(q.ZoneId is not null)
        {
            query = query.Where(a => a.ZoneId == q.ZoneId);
        }
        if (q.MeterId is { } meterId)
        {
            query = query.Where(a => a.MeterId == meterId);
        }
        if(q.Severity is not null)
        {
            query = query.Where(a => a.Severity == q.Severity);
        }
        if(q.Status is not null)
        {
            query = query.Where(a => a.Status == q.Status);
        }
        if (!string.IsNullOrWhiteSpace(q.Type))
        {
            string type = q.Type.Trim();
            query = query.Where(a => a.Type == type);
        }
        
        int total = await query.CountAsync(ct);

        var ordered = query.SortBy(q.Sort, Sorts, "-createdAt");

        var items = await ordered
            .ThenBy(a => a.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AlertDto>(items, q.Page, q.PageSize, total);
    }

    public Task<AlertDto?> GetAsync(int id, CancellationToken ct) =>
        Project().FirstOrDefaultAsync(a => a.Id == id, ct);
}
