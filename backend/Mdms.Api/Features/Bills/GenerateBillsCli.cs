using System.Globalization;
using Mdms.Api.Common;

namespace Mdms.Api.Features.Bills;

internal static class GenerateBillsCli
{
    public const string Flag = "--generate-bills";

    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        int at = Array.IndexOf(args,Flag);
        if(at + 1 >= args.Length || !DateOnly.TryParseExact(args[at + 1] + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateOnly month))
        {
            app.Logger.LogError("Usage: {Flag} yyyy-MM, e.g. {Flag} 2026-11", Flag, Flag);
            return 2;
        }

        using IServiceScope scope = app.Services.CreateScope();
        var generator = scope.ServiceProvider.GetRequiredService<BillGenerator>();
        var result = await generator.GenerateAsync(month.Year, month.Month, CancellationToken.None);
        if(result.Outcome != Outcome.Ok)
        {
            app.Logger.LogError("Bills not generated: {Reason}", result.Title ?? string.Join(" ", result.Errors));
            return 1;
        }

        app.Logger.LogInformation("Bills for {Month:yyyy-MM}: {Created} created, {Skipped} skipped", month, result.Value!.Created, result.Value.Skipped);
        return 0;        
    }
}