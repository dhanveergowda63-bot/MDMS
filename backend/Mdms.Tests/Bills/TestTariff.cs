using Mdms.Api.Features.Bills;

namespace Mdms.Tests.Bills;

/// <summary>The official tariff from the brief, built in code so tests don't depend on appsettings.</summary>
internal static class TestTariff
{
    public static TariffOptions Official() => new()
    {
        Slabs = [new() { UpToUnits = 100, Rate = 3.50m }, new() { UpToUnits = 200, Rate = 4.80m }, new() { Rate = 6.00m }],
        FixedCharge = 50m,
        TaxRate = 0.05m,
        LateFee = 25m,
        DueDay = 12,
    };
}
