namespace Mdms.Api.Features.Bills;

public sealed record BillBreakdown(decimal Units, decimal Energy, decimal FixedCharge, decimal Tax, decimal Total);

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
}