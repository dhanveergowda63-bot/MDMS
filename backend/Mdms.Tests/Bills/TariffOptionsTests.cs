using Mdms.Api.Features.Bills;

namespace Mdms.Tests.Bills;

public class TariffOptionsTests
{
    [Fact]
    public void The_official_tariff_is_valid()
    {
        Assert.True(TestTariff.Official().IsValid());
    }

    public static TheoryData<string> BrokenTariffs => new()
    {
        "no slabs",
        "last slab has a limit",
        "limits not ascending",
        "middle slab without a limit",
        "zero rate",
        "tax rate of 100%",
        "negative fixed charge",
        "due day 40",
        "due day 0",
    };

    [Theory]
    [MemberData(nameof(BrokenTariffs))]
    public void A_broken_tariff_is_rejected(string broken)
    {
        TariffOptions tariff = TestTariff.Official();
        switch (broken)
        {
            case "no slabs": tariff.Slabs.Clear(); break;
            case "last slab has a limit": tariff.Slabs[2].UpToUnits = 300; break;
            case "limits not ascending": tariff.Slabs[1].UpToUnits = 50; break;
            case "middle slab without a limit": tariff.Slabs[1].UpToUnits = null; break;
            case "zero rate": tariff.Slabs[0].Rate = 0; break;
            case "tax rate of 100%": tariff.TaxRate = 1m; break;
            case "negative fixed charge": tariff.FixedCharge = -1m; break;
            case "due day 40": tariff.DueDay = 40; break;
            case "due day 0": tariff.DueDay = 0; break;
        }

        Assert.False(tariff.IsValid());
    }
}
