namespace Mdms.Api.Features.Settings;

/// <summary>dotnet Mdms.Api.dll --retention-cleanup [--dry-run]: deletes data past the Enterprise retention settings.</summary>
internal static class RetentionCleanupCli
{
    public const string Flag = "--retention-cleanup";
    public const string DryRunFlag = "--dry-run";

    /// <summary>The process exit code: 0 done, 1 no Enterprise settings.</summary>
    public static async Task<int> RunAsync(WebApplication app, string[] args)
    {
        bool dryRun = args.Contains(DryRunFlag);
        using IServiceScope scope = app.Services.CreateScope();
        var cleanup = scope.ServiceProvider.GetRequiredService<RetentionCleanup>();
        RetentionResult? r = await cleanup.RunAsync(dryRun, CancellationToken.None);
        if (r is null)
        {
            app.Logger.LogError("No Enterprise settings found, nothing was deleted");
            return 1;
        }

        app.Logger.LogInformation(
            "{Mode}: {Readings} readings before {ReadingsBefore:yyyy-MM-dd}, {Alerts} resolved alerts before {AlertsBefore:yyyy-MM-dd}, {AuditLogs} audit logs before {AuditBefore:yyyy-MM-dd}",
            dryRun ? "Dry run, would delete" : "Deleted",
            r.Readings, r.ReadingsBefore, r.Alerts, r.AlertsBefore, r.AuditLogs, r.AuditLogsBefore);
        return 0;
    }
}