using Mdms.Api.Features.Bills;

namespace Mdms.Tests.Bills;

public class BillCalculatorTests
{
    private static TariffOptions Official() => new()
    {
        Slabs = [new() { UpToUnits = 100, Rate = 3.50m }, new() { UpToUnits = 200, Rate = 4.80m }, new() { Rate = 6.00m }],
        FixedCharge = 50m,
        TaxRate = 0.05m,
        LateFee = 25m,
        DueDay = 12,
    };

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
}