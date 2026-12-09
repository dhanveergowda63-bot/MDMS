using Mdms.Data.Entities;

namespace Mdms.Worker.MeterCommands;

internal enum DeliveryDecision { Acknowledge, Reject, Retry }

internal sealed class MeterCommandProcessor(
    IMeterCommandStore store, IMeterCommandHandler handler, TimeProvider clock, ILogger<MeterCommandProcessor> logger)
{
    private static readonly TimeSpan HandlerTimeout = TimeSpan.FromSeconds(10);

    public async Task<DeliveryDecision> ProcessAsync(int commandId, CancellationToken ct)
    {
        var command = await store.FindAsync(commandId, ct);
        if (command is null)
        {
            logger.LogWarning("Discarding delivery for missing meter command {CommandId}.", commandId);
            return DeliveryDecision.Reject;
        }

        if (command.Status is CommandStatus.Succeeded or CommandStatus.Failed)
        {
            logger.LogInformation("Skipping duplicate meter command {CommandId} in terminal state {Status}.", commandId, command.Status);
            return DeliveryDecision.Acknowledge;
        }

        if (command.Attempts >= MeterCommandStore.MaxAttempts)
        {
            if (!await store.TryFailExhaustedAsync(commandId, command.Attempts, ct)) return DeliveryDecision.Retry;
            logger.LogWarning("Meter command {CommandId} exhausted {Attempts} attempts before saving a result.", commandId, command.Attempts);
            return DeliveryDecision.Acknowledge;
        }

        if (!await store.TryClaimAsync(commandId, command.Attempts, ct)) return DeliveryDecision.Retry;

        int attempt = command.Attempts + 1;
        if (command.Status == CommandStatus.Processing)
            logger.LogInformation("Recovered interrupted meter command {CommandId} at attempt {Attempt}.", commandId, attempt);
        logger.LogInformation("Claimed meter command {CommandId} ({CommandType}), attempt {Attempt}.",
            commandId, command.CommandType, attempt);

        CommandOutcome outcome;
        using var deadline = new CancellationTokenSource(HandlerTimeout, clock);
        using var handlerCancellation = CancellationTokenSource.CreateLinkedTokenSource(ct, deadline.Token);
        try
        {
            outcome = await handler.ExecuteAsync(command, handlerCancellation.Token);
            handlerCancellation.Token.ThrowIfCancellationRequested();
        }
        catch (Exception ex) when (!ct.IsCancellationRequested)
        {
            bool transient = MeterCommandStore.IsDatabaseFailure(ex) ||
                ex is OperationCanceledException && deadline.IsCancellationRequested;
            logger.LogWarning("Meter command {CommandId} attempt {Attempt} ended with {FailureType}.",
                commandId, attempt, ex.GetType().Name);

            if (transient && attempt < MeterCommandStore.MaxAttempts)
            {
                if (await store.TryReleaseForRetryAsync(commandId, attempt, ct))
                    logger.LogInformation("Scheduled retry for meter command {CommandId} after attempt {Attempt}.", commandId, attempt);
                return DeliveryDecision.Retry;
            }

            outcome = new(false, transient
                ? "Processing failed after three attempts."
                : "The meter command could not be processed.");
        }

        ct.ThrowIfCancellationRequested();
        if (!await store.TryCompleteAsync(commandId, attempt, outcome, ct)) return DeliveryDecision.Retry;

        logger.LogInformation("Meter command {CommandId} finished with {Status} on attempt {Attempt}.",
            commandId, outcome.Succeeded ? CommandStatus.Succeeded : CommandStatus.Failed, attempt);
        return DeliveryDecision.Acknowledge;
    }
}
