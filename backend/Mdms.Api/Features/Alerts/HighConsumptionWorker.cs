using Mdms.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Alerts;

internal sealed class HighConsumptionWorker(
    IOptions<HighConsumptionOptions> options,
    HighConsumptionWorkQueue work,
    IServiceScopeFactory scopes,
    TimeProvider clock,
    ILogger<HighConsumptionWorker> logger) : BackgroundService
{
    private const string RequiredMigration = "20261207141112_AddAutomaticAlertPersistence";
    private int recoveryCursor;
    private DateTimeOffset nextFailureLogAt;
    private DateTimeOffset nextSettingsLogAt;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled) return;

        var interval = TimeSpan.FromSeconds(settings.RecoveryIntervalSeconds);
        try
        {
            while (!await IsSchemaReadyAsync(stoppingToken))
                await Task.Delay(interval, clock, stoppingToken);

            await RecoverAsync(settings, stoppingToken);
            using var timer = new PeriodicTimer(interval, clock);
            var nextSweep = timer.WaitForNextTickAsync(stoppingToken).AsTask();
            var nextBatch = work.WaitAsync(stoppingToken).AsTask();
            while (!stoppingToken.IsCancellationRequested)
            {
                await Task.WhenAny(nextBatch, nextSweep);
                if (nextBatch.IsCompleted)
                {
                    if (!await nextBatch) return;
                    await EvaluateAsync(work.TakeBatch(settings.BatchSize), stoppingToken);
                    nextBatch = work.WaitAsync(stoppingToken).AsTask();
                }
                if (nextSweep.IsCompleted)
                {
                    if (!await nextSweep) return;
                    await RecoverAsync(settings, stoppingToken);
                    nextSweep = timer.WaitForNextTickAsync(stoppingToken).AsTask();
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // Normal host shutdown.
        }
    }

    private async Task<bool> IsSchemaReadyAsync(CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
            var migrations = await db.Database.GetAppliedMigrationsAsync(ct);
            if (migrations.Contains(RequiredMigration, StringComparer.Ordinal)) return true;

            if (ShouldLogFailure())
                logger.LogWarning("High-consumption evaluation is waiting for migration {Migration}.", RequiredMigration);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure()) logger.LogError(error, "Could not check high-consumption schema readiness.");
        }
        return false;
    }

    private async Task RecoverAsync(HighConsumptionOptions settings, CancellationToken ct)
    {
        long dropped = work.TakeDroppedCount();
        if (dropped > 0)
            logger.LogWarning("High-consumption queue dropped {Count} signals. The recovery scan revisits recent meter days.", dropped);

        try
        {
            var today = MeterAlertDay.DateInIst(clock.GetUtcNow());
            int firstDay = Math.Max(0, today.DayNumber - settings.RecoveryLookbackDays + 1);
            var dates = Enumerable.Range(firstDay, today.DayNumber - firstDay + 1)
                .Select(DateOnly.FromDayNumber).ToArray();
            int meterLimit = Math.Max(1, settings.BatchSize / dates.Length);
            int[] meterIds;
            await using (var scope = scopes.CreateAsyncScope())
            {
                var evaluator = scope.ServiceProvider.GetRequiredService<HighConsumptionEvaluator>();
                meterIds = await evaluator.FindRecoveryMetersAsync(recoveryCursor, meterLimit, dates[0], today, ct);
            }
            recoveryCursor = meterIds.Length == meterLimit ? meterIds[^1] : 0;

            foreach (var batch in meterIds.SelectMany(id => dates.Select(date => new MeterAlertDay(id, date))).Chunk(settings.BatchSize))
                await EvaluateAsync(batch, ct);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure()) logger.LogError(error, "High-consumption recovery page failed.");
        }
    }

    private async Task EvaluateAsync(IReadOnlyList<MeterAlertDay> batch, CancellationToken ct)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var evaluator = scope.ServiceProvider.GetRequiredService<HighConsumptionEvaluator>();
            var result = await evaluator.EvaluateAsync(batch, ct);

            var now = clock.GetUtcNow();
            if (result.InvalidSettingMeterCount > 0 && now >= nextSettingsLogAt)
            {
                nextSettingsLogAt = now.AddMinutes(1);
                logger.LogWarning("Skipped high-consumption evaluation for {Count} meters with missing or invalid zone thresholds.",
                    result.InvalidSettingMeterCount);
            }

            // D2.6 can consume these committed IDs. Conflicts do not return an ID.
            if (result.AlertIds.Count > 0)
                logger.LogInformation("Created {Count} high-consumption alerts.", result.AlertIds.Count);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure())
                logger.LogError(error, "High-consumption evaluation failed for a batch of {Count} meter days.", batch.Count);
        }
    }

    private bool ShouldLogFailure()
    {
        var now = clock.GetUtcNow();
        if (now < nextFailureLogAt) return false;
        nextFailureLogAt = now.AddMinutes(1);
        return true;
    }
}
