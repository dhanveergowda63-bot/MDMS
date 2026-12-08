namespace Mdms.Api.Features.Bills;

/// <summary>dotnet Mdms.Api.dll --reprice-seeded-bills: one-off recalculation of the seeded bills (see SeededBillRepricer).</summary>
internal static class RepriceSeededBillsCli
{
    public const string Flag = "--reprice-seeded-bills";

    /// <summary>The process exit code: 0 done.</summary>
    public static async Task<int> RunAsync(WebApplication app)
    {
        using IServiceScope scope = app.Services.CreateScope();
        var repricer = scope.ServiceProvider.GetRequiredService<SeededBillRepricer>();
        RepriceResult result = await repricer.RepriceAsync(CancellationToken.None);

        app.Logger.LogInformation("{Repriced} seeded bills repriced, {Skipped} skipped because they are already paid online",
            result.Repriced, result.SkippedWithPayments);
        return 0;
    }
}
