using System.Globalization;
using Mdms.Api.Common;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Notifications;
using Mdms.Contracts.Bills;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Bills;

public sealed class BillGenerator (
    MdmsDbContext db, 
    IOptions<TariffOptions> tariffOptions, 
    AuditWriter audit, 
    NotificationService notifications, 
    TimeProvider clock)
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private const int LatebillingDaysToPay = 7;

    private static DateTimeOffset IstMidnightUtc(DateOnly day) =>
        new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();

    private static DateOnly IstDate(DateTimeOffset time) => DateOnly.FromDateTime(time.ToOffset(Ist).DateTime);

    public async Task<CommandResult<GenerateBillsResult>> GenerateAsync(int year, int month, CancellationToken ct)
    {
        DateOnly today = IstDate(clock.GetUtcNow());
        var first = new DateOnly(year, month, 1);
        DateOnly next = first.AddMonths(1);
        if (next > today)
        {
            return CommandResult<GenerateBillsResult>.Invalid("month", "Only a finished month can be billed.");
        }

        TariffOptions tariff = tariffOptions.Value;
        var due = new DateOnly(next.Year, next.Month, tariff.DueDay);
        if (due < today)
        {
            due = today.AddDays(LatebillingDaysToPay);
        }

                // Active meters of active customers, installed by the end of the month.
        var meters = await db.Meters.AsNoTracking()
            .Where(m => m.Status == MeterStatus.Active && m.InstalledOn < next
                && m.Owner.Role == RoleValues.Customer && m.Owner.Status == ActiveStatus.Active)
            .Select(m => new { m.MeterId, m.OwnerId })
            .ToListAsync(ct);

        var alreadyBilled = (await db.Bills
            .Where(b => b.BillingMonth == first)
            .Select(b => b.CustomerId)
            .ToListAsync(ct)).ToHashSet();

        DateTimeOffset start = IstMidnightUtc(first), end = IstMidnightUtc(next);
        var readingsByMeter = (await db.MeterReadings.AsNoTracking()
            .Where(r => r.ReadAt >= start && r.ReadAt < end)
            .OrderBy(r => r.ReadAt)
            .Select(r => new { r.MeterId, r.ReadAt, r.RegisterKwh, r.ConsumptionKwh })
            .ToListAsync(ct)).ToLookup(r => r.MeterId);


                var created = new List<Bill>();
        int skipped = 0;
        foreach (var customer in meters.GroupBy(m => m.OwnerId))
        {
            if (alreadyBilled.Contains(customer.Key))
            {
                skipped++;
                continue;
            }

            // One line per meter per India day.
            List<BillDay> lines = customer
                .SelectMany(m => readingsByMeter[m.MeterId])
                .GroupBy(r => (r.MeterId, Day: IstDate(r.ReadAt)))
                .Select(g => new BillDay
                {
                    MeterId = g.Key.MeterId,
                    Day = g.Key.Day,
                    ReadingKwh = g.Last().RegisterKwh,
                    ConsumptionKwh = g.Sum(r => r.ConsumptionKwh),
                })
                .OrderBy(d => d.Day).ThenBy(d => d.MeterId)
                .ToList();

            // Daily cost = energy of the month so far minus energy before this line.
            // Both are rounded, so the lines add up exactly to EnergyCharge.
            decimal[] costs = BillCalculator.DailyCosts(lines.Select(l => l.ConsumptionKwh).ToList(), tariff);
            for (int i = 0; i < lines.Count; i++)
            {
                lines[i].Cost = costs[i];
            }
            // Billed on the units shown on the bill (2 decimals), so units x tariff = amount.
            decimal units = BillCalculator.Money(lines.Sum(l => l.ConsumptionKwh));

            BillBreakdown amounts = BillCalculator.Calculate(units, tariff);
            created.Add(new Bill
            {
                CustomerId = customer.Key,
                BillingMonth = first,
                UnitsKwh = units,
                Amount = amounts.Total,
                EnergyCharge = amounts.EnergyCharge,
                FixedCharge = amounts.FixedCharge,
                TaxAmount = amounts.TaxCharge,
                GeneratedOn = today,
                DueDate = due,
                Status = BillStatus.Pending,
                Days = lines,
            });
        }


                db.Bills.AddRange(created);
        audit.Add("Generate bills", "Bill", first.ToString("yyyy-MM", CultureInfo.InvariantCulture), zoneId: null);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // The unique (customer, month) index: another run saved bills for this month first.
            return CommandResult<GenerateBillsResult>.Conflict("Bills for this month are being generated by another run. Try again.");
        }

        // After the save: a failed email must not undo the bills.
        foreach (Bill bill in created)
        {
            await notifications.NotifyAsync(bill.CustomerId, NotificationTypes.BillGenerated,
                string.Create(CultureInfo.InvariantCulture, $"Bill for {first:MMMM yyyy}"),
                string.Create(CultureInfo.InvariantCulture, $"Rs {bill.Amount:N2} is due on {bill.DueDate:d MMM yyyy}."),
                ct);
        }

        return CommandResult<GenerateBillsResult>.Ok(new GenerateBillsResult { Created = created.Count, Skipped = skipped });
    }
}
