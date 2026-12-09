namespace Mdms.Api.Features.MeterCommands;

internal sealed class PendingMeterCommandPublisher(
    IConfiguration configuration, IServiceScopeFactory scopes, TimeProvider clock, ILogger<PendingMeterCommandPublisher> logger)
    : BackgroundService
{
    private static readonly TimeSpan Interval = TimeSpan.FromSeconds(30);
    private const int BatchSize = 100;

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        if (!configuration.GetValue("MeterCommandPublishing:RecoveryEnabled", true)) return;

        using var timer = new PeriodicTimer(Interval, clock);
        while (await timer.WaitForNextTickAsync(ct))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                var dispatch = scope.ServiceProvider.GetRequiredService<MeterCommandDispatch>();
                var ids = await dispatch.GetPendingIdsAsync(clock.GetUtcNow() - Interval, BatchSize, ct);
                await dispatch.DispatchAsync(ids, ct);
            }
            catch (Exception ex) when (MeterCommandDispatch.IsDatabaseFailure(ex))
            {
                logger.LogWarning("Could not scan for pending meter commands ({FailureType}).", ex.GetType().Name);
            }
        }
    }
}
