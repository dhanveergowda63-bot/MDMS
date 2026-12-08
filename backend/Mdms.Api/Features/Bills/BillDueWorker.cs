using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Bills;

/// <summary>Runs BillDueProcessor at start and then every IntervalMinutes, when BillDueJob:Enabled is true.</summary>
public sealed class BillDueWorker(
    IServiceScopeFactory scopes,
    IOptions<BillDueOptions> options,
    TimeProvider clock,
    ILogger<BillDueWorker> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
        {
            return;
        }

        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(options.Value.IntervalMinutes), clock);
        do
        {
            try
            {
                // Scoped services (DbContext) need their own scope outside an HTTP request.
                using IServiceScope scope = scopes.CreateScope();
                BillDueResult result = await scope.ServiceProvider.GetRequiredService<BillDueProcessor>().RunAsync(stoppingToken);
                if (result.Overdue + result.Reminded > 0)
                {
                    logger.LogInformation("Due bills: {Overdue} marked overdue, {Reminded} reminded", result.Overdue, result.Reminded);
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                // A failed run (DB down) must not stop the worker; the next tick tries again.
                logger.LogError(ex, "Due bill check failed");
            }
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}