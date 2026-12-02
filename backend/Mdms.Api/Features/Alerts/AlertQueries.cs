using Mdms.Contracts.Common;
using Mdms.Contracts.Alerts;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;
using Mdms.Data.Entities;

namespace Mdms.Api.Features.Alerts;

public sealed class AlertQueries(MdmsDbContext db)
{
    private IQueryable<AlertDto> Project() =>
        db.Alerts.AsNoTracking().Select(a => new AlertDto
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
            ZoneId = a.Meter.ZoneId,
            ZoneName = a.Meter.Zone.Name
        });

    public async Task<PagedResult<AlertDto>> ListAsync(AlertListQuery q, CancellationToken ct)
    {
        var query = Project();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            string search = q.Search.Trim().ToLower();
            query = query.Where(a => a.MeterNumber.ToLower().Contains(search) || a.Type.ToLower().Contains(search));
        }
        if(q.ZoneId is not null)
        {
            query = query.Where(a => a.ZoneId == q.ZoneId);
        }
        if(q.Unresolved == true)
        {
            query = query.Where(a => a.Status != AlertStatus.Resolved);
        }
        if(q.Severity is not null)
        {
            query = query.Where(a => a.Severity == q.Severity);
        }
        if(q.Status is not null)
        {
            query = query.Where(a => a.Status == q.Status);
        }
        
        int total = await query.CountAsync(ct);

        IOrderedQueryable<AlertDto> ordered = q.Sort switch
        {
            "createdAt" => query
                .OrderBy(a => a.CreatedAt),
            _ => query.OrderByDescending(a => a.CreatedAt)
        };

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