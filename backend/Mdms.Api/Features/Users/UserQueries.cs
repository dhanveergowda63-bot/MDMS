using Mdms.Api.Common;
using Mdms.Contracts.Common;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Users;

public sealed class UserQueries(MdmsDbContext db, ICurrentUser user)
{
    private static readonly SortMap<UserDto> Sorts = new()
    {
        ["id"] = u => u.Id,
        ["name"] = u => u.Name,
        ["email"] = u => u.Email,
        ["phone"] = u => u.Phone,
        ["role"] = u => u.Role,
        ["zoneId"] = u => u.ZoneId,
        ["status"] = u => u.Status,
        ["meterCount"] = u => u.MeterCount,
        ["createdAt"] = u => u.CreatedAt
    };
    public IQueryable<UserDto> Project()
    {
        IQueryable<User> users = db.Users.AsNoTracking();

        if (user.IsInRole(Roles.ZoneAdmin))
        {
            int zoneId = user.RequireZoneId();
            users = users.Where(u => u.ZoneId == zoneId);
        }
        else if (user.IsInRole(Roles.Customer))
        {
            int userId = user.UserId;
            users = users.Where(u => u.UserId == userId);
        }

        return users.Select(u => new UserDto
        {
            Id = u.UserId,
            Name = u.Name,
            Email = u.Email,
            Phone = u.Phone,
            Role = u.Role,
            ZoneId = u.ZoneId,
            ZoneName = u.Zone != null ? u.Zone.Name : null,
            Status = u.Status,
            CreatedAt = u.CreatedAt,
            MeterCount = u.Meters.Count
        });
    }
    
    public async Task<PagedResult<UserDto>> ListAsync(UserListQuery q, CancellationToken ct)
    {
        var query = Project();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            string search = q.Search.Trim().ToLower();
            query = query.Where(u => u.Name.ToLower().Contains(search) || u.Email.ToLower().Contains(search));
        }
        if(q.Status is not null)
        {
            query = query.Where(u => u.Status == q.Status);
        }
        if(q.ZoneId is not null)
        {
            query = query.Where(u => u.ZoneId == q.ZoneId);
        }
        if(q.Role is not null)
        {
            query = query.Where(u => u.Role == q.Role);
        }
        

        int total = await query.CountAsync(ct);

        var ordered = query.SortBy(q.Sort, Sorts, "name");

        var items = await ordered
            .ThenBy(u => u.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<UserDto>(items, q.Page, q.PageSize, total);
    } 

    public Task<UserDto?> GetAsync(int id, CancellationToken ct) =>
        Project().FirstOrDefaultAsync(u => u.Id == id, ct);

    public async Task<UserStatsDto> StatsAsync(int year, CancellationToken ct)
    {
        var cutoff = new DateTimeOffset(year + 1, 1, 1, 0, 0, 0, TimeSpan.FromHours(5.5)).ToUniversalTime();
        var counts = await db.Users
            .Where(u => u.CreatedAt < cutoff)
            .GroupBy(u => u.Status)
            .Select(g => new{Status = g.Key, Count = g.Count()})
            .ToListAsync(ct);

        return new UserStatsDto
        {
            Active = counts.FirstOrDefault(c => c.Status == ActiveStatus.Active)?.Count ?? 0,
            Deactivated = counts.FirstOrDefault(c => c.Status == ActiveStatus.Deactivated)?.Count ?? 0
        };
    }
        
}