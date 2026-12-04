using Mdms.Api.Common;
using Mdms.Contracts.Common;
using Mdms.Contracts.Zones;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Zones;

public sealed class ZoneQueries(MdmsDbContext db, ICurrentUser user)
{
    private static readonly SortMap<ZoneDto> Sorts = new()
    {
        ["id"] = z => z.Id,
        ["name"] = z => z.Name,
        ["adminName"] = z => z.AdminName,
        ["location"] = z => z.Location,
        ["status"] = z => z.Status,
        ["totalMeters"] = z => z.TotalMeters,
        ["totalUsers"] = z => z.TotalUsers
    };
    public IQueryable<ZoneDto> Project()
    {
        IQueryable<Zone> zones = db.Zones.AsNoTracking();

        if (!user.IsInRole(Roles.Enterprise))
        {
            int zoneId = user.RequireZoneId();
            zones = zones.Where(z => z.ZoneId == zoneId);
        }

        return zones.Select(z => new ZoneDto
        {
            Id = z.ZoneId,
            Name = z.Name,
            Location = z.Location,
            Pincode = z.Pincode,
            Latitude = z.Latitude,
            Longitude = z.Longitude,
            Description = z.Description,
            AdminId = z.Users.Where(u => u.Role == RoleValues.ZoneAdmin).Select(u => (int?)u.UserId).FirstOrDefault(),
            AdminName = z.Users.Where(u => u.Role == RoleValues.ZoneAdmin).Select(u => u.Name).FirstOrDefault(),
            Status = z.Status,
            TotalMeters = z.Meters.Count(),
            TotalUsers = z.Users.Count(u => u.Role == RoleValues.Customer)
        });
    }

    public async Task<PagedResult<ZoneDto>> ListAsync(ZoneListQuery q, CancellationToken ct)
    {
        var query = Project();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            string search = q.Search.Trim().ToLower();
            query = query.Where(z => z.Name.ToLower().Contains(search) || z.Location.ToLower().Contains(search));
        }
        if (q.Status is not null)
        {
            query = query.Where(z => z.Status == q.Status);
        }

        int total = await query.CountAsync(ct);

        var ordered = query.SortBy(q.Sort, Sorts, "name");

        var items = await ordered
            .ThenBy(z => z.Id)
            .Skip((q.Page -1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<ZoneDto>(items, q.Page, q.PageSize, total);
    }

    public Task<ZoneDto?> GetAsync(int id, CancellationToken ct) => 
        Project().FirstOrDefaultAsync(z => z.Id == id, ct);

    /// <summary>Active meters and customers of the zone; null when the zone is not visible to the caller.</summary>
    public async Task<ZoneImpactDto?> ImpactAsync(int id, CancellationToken ct)
    {
        if (!await Project().AnyAsync(z => z.Id == id, ct))
        {
            return null;
        }

        return new ZoneImpactDto
        {
            ActiveMeters = await db.Meters.CountAsync(m => m.ZoneId == id && m.Status == MeterStatus.Active, ct),
            ActiveCustomers = await db.Users.CountAsync(
                u => u.ZoneId == id && u.Role == RoleValues.Customer && u.Status == ActiveStatus.Active, ct),
        };
    }
}