using Mdms.Api.Features.Notifications;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Alerts;

internal sealed class HighConsumptionWorker(
    IOptions<HighConsumptionOptions> options,
    HighConsumptionWorkQueue work,
    IServiceScopeFactory scopes,
    AutomaticAlertNotifications notifications,
    TimeProvider clock,
    ILogger<HighConsumptionWorker> logger) : BackgroundService
{
    private const string RequiredMigration = "20261208044804_MakeAlertOccurrencesDurable";
    private const string ActivationMigration = "20261208044947_MoveMeterActivationToApplication";
    private bool scheduledSchemaReady;
    private int recoveryCursor;
    private int scheduledCursor;
    private DateTimeOffset nextFailureLogAt;
    private DateTimeOffset nextSettingsLogAt;
    private DateTimeOffset nextRuleSettingsLogAt;
    private DateTimeOffset nextLegacyLogAt;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value;
        if (!settings.Enabled) return;

        var interval = TimeSpan.FromSeconds(settings.RecoveryIntervalSeconds);
        try
        {
            while (!await IsSchemaReadyAsync(stoppingToken))
                await Task.Delay(interval, clock, stoppingToken);

            await SweepAsync(settings, stoppingToken);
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
                    if (!scheduledSchemaReady) await IsSchemaReadyAsync(stoppingToken);
                    await SweepAsync(settings, stoppingToken);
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
            if (migrations.Contains(RequiredMigration, StringComparer.Ordinal))
            {
                scheduledSchemaReady = migrations.Contains(ActivationMigration, StringComparer.Ordinal);
                if (!scheduledSchemaReady && ShouldLogFailure())
                    logger.LogWarning("Low-consumption and inactivity evaluation are waiting for migration {Migration}.", ActivationMigration);
                return true;
            }

            if (ShouldLogFailure())
                logger.LogWarning("Automatic alert evaluation is waiting for migration {Migration}.", RequiredMigration);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure()) logger.LogError(error, "Could not check automatic alert schema readiness.");
        }
        return false;
    }

    private async Task SweepAsync(HighConsumptionOptions settings, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        await RecoverAsync(settings, now, ct);
        if (scheduledSchemaReady) await RunScheduledPageAsync(settings, now, ct);
    }

    private async Task RecoverAsync(HighConsumptionOptions settings, DateTimeOffset now, CancellationToken ct)
    {
        long dropped = work.TakeDroppedCount();
        if (dropped > 0)
            logger.LogWarning("The alert evaluation queue dropped {Count} signals. The recovery scan revisits recent meter days.", dropped);

        try
        {
            var today = MeterAlertDay.DateInIst(now);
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
            if (ShouldLogFailure()) logger.LogError(error, "Reading alert recovery page failed.");
        }
    }

    private async Task RunScheduledPageAsync(HighConsumptionOptions settings, DateTimeOffset now, CancellationToken ct)
    {
        try
        {
            var days = ScheduledAlertEvaluator.CompletedDays(now, settings);
            int limit = Math.Max(1, settings.BatchSize / Math.Max(1, days.Length));
            int[] meterIds;
            await using (var scope = scopes.CreateAsyncScope())
            {
                var evaluator = scope.ServiceProvider.GetRequiredService<ScheduledAlertEvaluator>();
                meterIds = await evaluator.FindActiveMetersAsync(scheduledCursor, limit, ct);
            }
            scheduledCursor = meterIds.Length == limit ? meterIds[^1] : 0;
            if (meterIds.Length == 0) return;

            await EvaluateRuleAsync<ScheduledAlertEvaluator>("Inactivity",
                (evaluator, token) => evaluator.EvaluateInactiveAsync(meterIds, now, token), ct);
            foreach (var batch in meterIds.SelectMany(id => days.Select(day => new MeterAlertDay(id, day))).Chunk(settings.BatchSize))
            {
                await EvaluateRuleAsync<ScheduledAlertEvaluator>("Low consumption",
                    (evaluator, token) => evaluator.EvaluateLowAsync(batch, now, token), ct);
            }
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure()) logger.LogError(error, "Scheduled alert recovery page failed.");
        }
    }

    private async Task EvaluateRuleAsync<TEvaluator>(string rule,
        Func<TEvaluator, CancellationToken, Task<EvaluationResult>> evaluate, CancellationToken ct) where TEvaluator : notnull
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var evaluator = scope.ServiceProvider.GetRequiredService<TEvaluator>();
            var result = await evaluate(evaluator, ct);
            var now = clock.GetUtcNow();
            if (result.InvalidSettingMeterCount > 0 && now >= nextRuleSettingsLogAt)
            {
                nextRuleSettingsLogAt = now.AddMinutes(1);
                logger.LogWarning("{Rule}: skipped {Count} meters with missing or invalid zone thresholds.",
                    rule, result.InvalidSettingMeterCount);
            }
            if (result.MissingMonitoringStartCount > 0 && now >= nextLegacyLogAt)
            {
                nextLegacyLogAt = now.AddMinutes(1);
                logger.LogWarning("Skipped inactivity evaluation for {Count} legacy meters without a reading or activation timestamp.",
                    result.MissingMonitoringStartCount);
            }
            if (result.AlertIds.Count > 0)
            {
                logger.LogInformation("{Rule}: created {Count} alerts.", rule, result.AlertIds.Count);
                await notifications.SendAsync(result.AlertIds, ct);
            }
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure()) logger.LogError(error, "{Rule} evaluation failed.", rule);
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

            if (result.AlertIds.Count > 0)
            {
                logger.LogInformation("Created {Count} high-consumption alerts.", result.AlertIds.Count);
                await notifications.SendAsync(result.AlertIds, ct);
            }
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            if (ShouldLogFailure())
                logger.LogError(error, "High-consumption evaluation failed for a batch of {Count} meter days.", batch.Count);
        }

        if (options.Value.AbnormalReadingEnabled)
            await EvaluateRuleAsync<AbnormalReadingEvaluator>("Abnormal reading frequency",
                (evaluator, token) => evaluator.EvaluateAsync(batch, token), ct);
    }

    private bool ShouldLogFailure()
    {
        var now = clock.GetUtcNow();
        if (now < nextFailureLogAt) return false;
        nextFailureLogAt = now.AddMinutes(1);
        return true;
    }
}
