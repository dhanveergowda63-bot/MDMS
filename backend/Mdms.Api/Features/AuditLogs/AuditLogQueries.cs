using Mdms.Contracts.Common;
using Mdms.Contracts.AuditLogs;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;
using Mdms.Data.Entities;
using Mdms.Api.Common;

namespace Mdms.Api.Features.AuditLogs;

public sealed class AuditLogQueries(MdmsDbContext db)
{
    private static readonly SortMap<AuditLogDto> Sorts = new()
    {
        ["id"] = a => a.Id,
        ["loggedAt"] = a => a.LoggedAt,
        ["userName"] = a => a.UserName,
        ["actionType"] = a => a.ActionType,
        ["resourceType"] = a => a.ResourceType,
        ["status"] = a => a.Status
    };
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();
    private IQueryable<AuditLogDto> Project() =>
        db.AuditLogs.AsNoTracking().Select(l => new AuditLogDto
        {
            Id = l.LogId,
            LoggedAt = l.LoggedAt,
            ZoneId = l.ZoneId,
            ActionType = l.ActionType,
            ResourceType = l.ResourceType,
            ResourceId = l.ResourceId,
            Status = l.Status,
            UserName = l.User != null ? l.User.Name : null,
            Role = l.User != null ? l.User.Role : null,
            UserId = l.UserId
        });

    public async Task<PagedResult<AuditLogDto>> ListAsync(AuditLogListQuery q, CancellationToken ct)
    {
        var query = Project();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            string search = q.Search.Trim().ToLower();
            query = query.Where(l => l.UserName != null && l.UserName.ToLower().Contains(search) || l.ActionType.ToLower().Contains(search) || l.ResourceType.ToLower().Contains(search));
        }
        if (q.From is not null)
        {
            var from = IstMidnightUtc(q.From.Value);
            query = query.Where(l => l.LoggedAt >= from);
        }
        if (q.To is not null)
        {
            var to = IstMidnightUtc(q.To.Value.AddDays(1));
            query = query.Where(l => l.LoggedAt < to);
        }
        if(q.ZoneId is not null)
        {
            query = query.Where(l => l.ZoneId == q.ZoneId);
        }
        if(q.UserId is not null)
        {
            query = query.Where(l => l.UserId == q.UserId);
        }
        if(q.Status is not null)
        {
            query = query.Where(l => l.Status == q.Status);
        }
        
        
        int total = await query.CountAsync(ct);

        var ordered = query.SortBy(q.Sort, Sorts, "-loggedAt");

        var items = await ordered
            .ThenBy(l => l.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<AuditLogDto>(items, q.Page, q.PageSize, total);
    }

    public Task<AuditLogDto?> GetAsync(int id, CancellationToken ct) =>
        Project().FirstOrDefaultAsync(l => l.Id == id, ct);
}