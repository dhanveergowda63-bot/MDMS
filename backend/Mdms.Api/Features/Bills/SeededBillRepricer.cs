using Mdms.Api.Features.AuditLogs;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Bills;

public sealed record RepriceResult(int Repriced, int SkippedWithPayments);

/// <summary>
/// One-off: the seeded bills were made with an old flat rate. Recalculates them with the official
/// tariff from their own units. Only bills without a breakdown (the seed) and without payments are
/// touched, so a second run changes nothing. Status and dates stay as they were.
/// </summary>
public sealed class SeededBillRepricer(MdmsDbContext db, IOptions<TariffOptions> tariffOptions, AuditWriter audit)
{
    public async Task<RepriceResult> RepriceAsync(CancellationToken ct)
    {
        TariffOptions tariff = tariffOptions.Value;

        // A successful payment fixed the amount the customer paid; a failed attempt fixed nothing.
        int skipped = await db.Bills.CountAsync(
            b => b.EnergyCharge == null
                && db.Payments.Any(p => p.BillId == b.BillId && p.Status == PaymentStatus.Success), ct);

        List<Bill> bills = await db.Bills
            .Where(b => b.EnergyCharge == null
                && !db.Payments.Any(p => p.BillId == b.BillId && p.Status == PaymentStatus.Success))
            .Include(b => b.Days)
            .ToListAsync(ct);
        if (bills.Count == 0)
        {
            return new RepriceResult(0, skipped);
        }

        foreach (Bill bill in bills)
        {
            BillBreakdown amounts = BillCalculator.Calculate(bill.UnitsKwh, tariff);
            bill.Amount = amounts.Total;
            bill.EnergyCharge = amounts.EnergyCharge;
            bill.FixedCharge = amounts.FixedCharge;
            bill.TaxAmount = amounts.TaxCharge;
            bill.LateFee = bill.Status == BillStatus.Overdue ? tariff.LateFee : 0;

            List<BillDay> days = bill.Days.OrderBy(d => d.Day).ThenBy(d => d.MeterId).ToList();
            decimal[] costs = BillCalculator.DailyCosts(days.Select(d => d.ConsumptionKwh).ToList(), tariff);
            for (int i = 0; i < days.Count; i++)
            {
                days[i].Cost = costs[i];
            }
        }

        audit.Add("Reprice seeded bills", "Bill", $"{bills.Count} bills", zoneId: null);
        await db.SaveChangesAsync(ct);
        return new RepriceResult(bills.Count, skipped);
    }
}