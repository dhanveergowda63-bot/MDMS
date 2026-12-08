using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.CurrentUser;
using Mdms.Security.Authorization;
using Microsoft.EntityFrameworkCore;
using Mdms.Api.Common;


namespace Mdms.Api.Features.Meters;

public sealed class MeterQueries(MdmsDbContext db, ICurrentUser user)
{
    private static readonly SortMap<MeterDto> Sorts = new()
    {
        ["meterNumber"] = m => m.MeterNumber,
        ["ownerName"] = m => m.OwnerName,
        ["zoneName"] = m => m.ZoneName,
        ["tariffCategory"] = m => m.TariffCategory,
        ["status"] = m => m.Status,
        ["installedOn"] = m => m.InstalledOn,
        ["lastReadingKwh"] = m => m.LastReadingKwh ?? -1m,
        ["lastReadingAt"] = m => m.LastReadingAt ?? new DateTimeOffset(1970, 1, 1, 0, 0, 0, TimeSpan.Zero),
    };
    internal IQueryable<Meter> InScope()
    {
        IQueryable<Meter> meters = db.Meters.AsNoTracking();

        if (user.IsInRole(Roles.ZoneAdmin))
        {
            int zoneId = user.RequireZoneId();
            meters = meters.Where(m => m.ZoneId == zoneId);
        }
        else if (user.IsInRole(Roles.Customer))
        {
            int userId = user.UserId;
            meters = meters.Where(m => m.OwnerId == userId);
        }

        return meters;
    }

    public IQueryable<MeterDto> Project() =>
        InScope().Select(m => new MeterDto {
                Id = m.MeterId,
                MeterNumber = m.MeterNumber,
                OwnerId = m.OwnerId,
                OwnerName = m.Owner.Name,
                ZoneId = m.ZoneId,
                ZoneName = m.Zone.Name,
                Address = m.Address,
                Status = m.Status,
                TariffCategory = m.TariffCategory,
                InstalledOn = m.InstalledOn,
                Latitude = m.Latitude,
                Longitude = m.Longitude,
                LastReadingKwh = m.Readings.OrderByDescending(r => r.ReadAt).Select(r => (decimal?)r.RegisterKwh).FirstOrDefault(),
                LastReadingAt = m.Readings.OrderByDescending(r => r.ReadAt).Select(r => (DateTimeOffset?)r.ReadAt).FirstOrDefault(),
        });
    


    public async Task<PagedResult<MeterDto>> ListAsync(MeterListQuery q, CancellationToken ct)
    {
        var query = Project();

        if (!string.IsNullOrWhiteSpace(q.Search))
        {
            string search = q.Search.Trim().ToLower();
            query = query.Where(m => m.MeterNumber.ToLower().Contains(search) || m.OwnerName.ToLower().Contains(search) || m.Address.ToLower().Contains(search));
        }
        if (q.Status is not null)
        {
            query = query.Where(m => m.Status == q.Status);
        }
        if (q.ZoneId is not null)
        {
            query = query.Where(m => m.ZoneId == q.ZoneId);
        }
        if (q.OwnerId is not null)
        {
            query = query.Where(m => m.OwnerId == q.OwnerId);
        }
        if (q.TariffCategory is not null)
        {
            query = query.Where(m => m.TariffCategory == q.TariffCategory);
        }

        int total = await query.CountAsync(ct);

        var ordered = query.SortBy(q.Sort, Sorts, "meterNumber");

        var items = await ordered
            .ThenBy(m => m.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<MeterDto>(items, q.Page, q.PageSize, total);
    }

    public Task<MeterDto?> GetAsync(int id, CancellationToken ct) =>
        Project().FirstOrDefaultAsync(m => m.Id == id, ct);
     
}
