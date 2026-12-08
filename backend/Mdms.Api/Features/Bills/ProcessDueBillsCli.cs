namespace Mdms.Api.Features.Bills;

/// <summary>dotnet Mdms.Api.dll --process-due-bills: one run of the due-date check (overdue + reminders), for the demo or a scheduler.</summary>
internal static class ProcessDueBillsCli
{
    public const string Flag = "--process-due-bills";

    /// <summary>The process exit code: 0 done.</summary>
    public static async Task<int> RunAsync(WebApplication app)
    {
        using IServiceScope scope = app.Services.CreateScope();
        var processor = scope.ServiceProvider.GetRequiredService<BillDueProcessor>();
        BillDueResult result = await processor.RunAsync(CancellationToken.None);
        app.Logger.LogInformation("{Overdue} bills marked overdue, {Reminded} reminders sent", result.Overdue, result.Reminded);
        return 0;
    }
}
