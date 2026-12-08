using Mdms.Api.Features.Bills;

namespace Mdms.Tests.Bills;

public class BillCalculatorTests
{
    private static TariffOptions Official() => TestTariff.Official();

    public static TheoryData<decimal, decimal> OfficialCases => new()
    {
        { 0m, 52.50m },
        { 100m, 420.00m },
        { 101m, 425.04m },
        { 200m, 924.00m },
        { 201m, 930.30m },
        { 256m, 1276.80m },
    };

    [Theory]
    [MemberData(nameof(OfficialCases))]
    public void Total_matches_the_official_tariff(decimal units, decimal expected)
    {
        Assert.Equal(expected, BillCalculator.Calculate(units, Official()).Total);
    }

    [Fact]
    public void Worked_example_has_the_brief_breakdown()
    {
        BillBreakdown bill = BillCalculator.Calculate(256m, Official());

        Assert.Equal(1166.00m, bill.Energy);   // 100 x 3.50 + 100 x 4.80 + 56 x 6.00
        Assert.Equal(50.00m, bill.FixedCharge);
        Assert.Equal(60.80m, bill.Tax);        // 5% of 1216
        Assert.Equal(1276.80m, bill.Total);
    }

    [Fact]
    public void Stored_parts_always_add_up_to_the_total()
    {
        // Rounding each part on its own can be a paisa off the once-rounded total; the stored tax absorbs it.
        for (decimal units = 0m; units <= 400m; units += 0.37m)
        {
            BillBreakdown bill = BillCalculator.Calculate(units, Official());
            Assert.Equal(bill.Total, bill.EnergyCharge + bill.FixedCharge + bill.TaxCharge);
            Assert.True(Math.Abs(bill.TaxCharge - bill.Tax) <= 0.01m, $"tax off by more than a paisa at {units}");
        }
    }

    [Fact]
    public void Fractional_units_are_split_across_slabs()
    {
        // 100 x 3.50 + 0.5 x 4.80 = 352.40; (352.40 + 50) x 1.05 = 422.52
        Assert.Equal(422.52m, BillCalculator.Calculate(100.5m, Official()).Total);
    }

    [Fact]
    public void Total_is_rounded_once_half_away_from_zero()
    {
        var tariff = new TariffOptions
        {
            Slabs = [new() { Rate = 1m }],
            FixedCharge = 0m,
            TaxRate = 0.05m,
            DueDay = 12,
        };

        // 0.50 + 5% = 0.525: banker's rounding would give 0.52.
        Assert.Equal(0.53m, BillCalculator.Calculate(0.5m, tariff).Total);
    }

    [Fact]
    public void Negative_units_are_rejected()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => BillCalculator.Calculate(-1m, Official()));
    }

    [Fact]
    public void Daily_costs_cross_a_slab_and_add_up_to_the_energy_charge()
    {
        decimal[] costs = BillCalculator.DailyCosts([95m, 10m], Official());

        Assert.Equal(332.50m, costs[0]);               // 95 x 3.50
        Assert.Equal(41.50m, costs[1]);                // 5 x 3.50 + 5 x 4.80
        Assert.Equal(374.00m, costs.Sum());            // energy for 105 units
    }

    [Fact]
    public void Daily_costs_of_a_month_add_up_to_its_rounded_energy_charge()
    {
        // 30 days of 8.333 units: every day's own rounding would drift, the running total must not.
        decimal[] units = Enumerable.Repeat(8.333m, 30).ToArray();

        decimal[] costs = BillCalculator.DailyCosts(units, Official());

        decimal monthEnergy = BillCalculator.Money(BillCalculator.Calculate(units.Sum(), Official()).Energy);
        Assert.Equal(monthEnergy, costs.Sum());
        Assert.All(costs, c => Assert.True(c >= 0));
    }

    [Fact]
    public void A_month_without_readings_has_no_daily_costs()
    {
        Assert.Empty(BillCalculator.DailyCosts([], Official()));
    }
}
