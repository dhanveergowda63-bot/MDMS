namespace Mdms.Api.Features.Bills;

/// <summary>The exact result of the tariff, plus the rounded parts that are stored on a bill.</summary>
public sealed record BillBreakdown(decimal Units, decimal Energy, decimal FixedCharge, decimal Tax, decimal Total)
{
    public decimal EnergyCharge => BillCalculator.Money(Energy);

    // The tax shown on the bill is the rest of the once-rounded total, so the parts always add up to it.
    public decimal TaxCharge => Total - EnergyCharge - FixedCharge;
}

public static class BillCalculator
{
    public static BillBreakdown Calculate(decimal units, TariffOptions tariff)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(units);

        decimal energy = 0;
        decimal lower = 0;
        foreach (TariffSlab slab in tariff.Slabs)
        {
            decimal upper = Math.Min(units, slab.UpToUnits ?? units);
            if (upper > lower)
            {
                energy += (upper - lower) * slab.Rate;
            }
            lower = slab.UpToUnits ?? units;
        }

        decimal tax  = (energy + tariff.FixedCharge) * tariff.TaxRate;

        decimal total = Math.Round(energy + tariff.FixedCharge + tax, 2, MidpointRounding.AwayFromZero);
        return new BillBreakdown(units, energy, tariff.FixedCharge, tax, total);
    }

    /// <summary>
    /// The cost of each day: energy of the month so far minus energy before that day, both rounded,
    /// so the days add up exactly to the energy charge of the month's billed (2-decimal) units.
    /// </summary>
    public static decimal[] DailyCosts(IReadOnlyList<decimal> dailyUnits, TariffOptions tariff)
    {
        var costs = new decimal[dailyUnits.Count];
        decimal units = 0, before = 0;
        for (int i = 0; i < costs.Length; i++)
        {
            units += dailyUnits[i];
            decimal now = Money(Calculate(Money(units), tariff).Energy);
            costs[i] = now - before;
            before = now;
        }
        return costs;
    }

    public static decimal Money(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);
}