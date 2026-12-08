using Mdms.Contracts.Common;
using Mdms.Contracts.Bills;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Mdms.Security.CurrentUser;
using Mdms.Security.Authorization;
using Mdms.Api.Common;

namespace Mdms.Api.Features.Bills;

public sealed class BillQueries(MdmsDbContext db, ICurrentUser user)
{
    private static readonly SortMap<BillDto> Sorts = new()
    {
        ["month"] = b => b.Month,
        ["unitsKwh"] = b => b.UnitsKwh,
        ["amount"] = b => b.Amount,
        ["dueDate"] = b => b.DueDate,
        ["status"] = b => b.Status,
        ["paidOn"] = b => b.PaidOn ?? new DateOnly(1970,1,1),
    };
    public IQueryable<BillDto> Project()
    {
        IQueryable<Bill> bills = db.Bills.AsNoTracking();

        if (user.IsInRole(Roles.ZoneAdmin))
        {
            int zoneId = user.RequireZoneId();
            bills = bills.Where(b => b.Customer.ZoneId == zoneId);
        }
        else if (user.IsInRole(Roles.Customer))
        {
            int userId = user.UserId;
            bills = bills.Where(b => b.CustomerId == userId);
        }

        return bills.Select(b => new BillDto
        {
            Id = b.BillId,
           CustomerId = b.CustomerId,
           CustomerName = b.Customer.Name,
           Month = b.BillingMonth,
           UnitsKwh = b.UnitsKwh,
           Amount = b.Amount,
           // Same rule as BillAmounts.AmountDue (written out so EF can turn it into SQL).
           AmountDue = b.Amount + b.LateFee,
           GeneratedOn = b.GeneratedOn,
           DueDate = b.DueDate,
           Status = b.Status,
           PaidOn = b.PaidOn
        });
    }

    public async Task<PagedResult<BillDto>> ListAsync(BillListQuery q, CancellationToken ct)
    {
        var query = Project();

        if(q.CustomerId is not null)
        {
            query = query.Where(b => b.CustomerId == q.CustomerId);
        }
        if(q.Status is not null)
        {
            query = query.Where(b => b.Status == q.Status);
        }

        int total = await query.CountAsync(ct);

        var ordered = query.SortBy(q.Sort, Sorts, "-month");

        var items = await ordered
            .ThenBy(b => b.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<BillDto>(items, q.Page, q.PageSize, total);
    }

    public async Task<BillDetailsDto?> GetAsync(int id, CancellationToken ct)
    {
        var bill = await Project().FirstOrDefaultAsync(b => b.Id == id, ct);
        if (bill is null)
        {
            return null;
        }

        var days = await db.BillDays
            .AsNoTracking()
            .Where(d => d.BillId == id)
            .OrderBy(d => d.Day)
            .Select(d => new BillDayDto
            {
                Day = d.Day,
                MeterNumber = d.Meter.MeterNumber,
                ReadingKwh = d.ReadingKwh,
                ConsumptionKwh = d.ConsumptionKwh,
                Cost = d.Cost
            })
            .ToListAsync(ct);
        
        return new BillDetailsDto {Bill = bill, Days = days};
    }
}