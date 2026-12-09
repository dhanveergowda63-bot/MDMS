using System.Data.Common;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Worker.MeterCommands;

internal sealed record CommandSnapshot(string Status, int Attempts, int MeterId, string CommandType, int? ZoneId);

internal interface IMeterCommandStore
{
    Task<CommandSnapshot?> FindAsync(int commandId, CancellationToken ct);
    Task<bool> TryClaimAsync(int commandId, int priorAttempts, CancellationToken ct);
    Task<bool> TryCompleteAsync(int commandId, int attempt, CommandOutcome outcome, CancellationToken ct);
    Task<bool> TryReleaseForRetryAsync(int commandId, int attempt, CancellationToken ct);
    Task<bool> TryFailExhaustedAsync(int commandId, int attempts, CancellationToken ct);
}

internal sealed class MeterCommandStore(MdmsDbContext db) : IMeterCommandStore
{
    internal const int MaxAttempts = 3;
    internal const int LeaseSeconds = 60;

    public Task<CommandSnapshot?> FindAsync(int commandId, CancellationToken ct) =>
        db.MeterCommands.AsNoTracking().Where(c => c.MeterCommandId == commandId)
            .Select(c => new CommandSnapshot(c.Status, c.Attempts, c.MeterId, c.Request.CommandType, c.Request.ZoneId))
            .SingleOrDefaultAsync(ct);

    public async Task<bool> TryClaimAsync(int commandId, int priorAttempts, CancellationToken ct) =>
        await Claimable(commandId, priorAttempts).Where(c => c.Attempts < MaxAttempts)
            .ExecuteUpdateAsync(update => update
                .SetProperty(c => c.Status, CommandStatus.Processing)
                .SetProperty(c => c.Attempts, c => c.Attempts + 1)
                .SetProperty(c => c.StartedAt, c => DateTimeOffset.UtcNow)
                .SetProperty(c => c.CompletedAt, (DateTimeOffset?)null)
                .SetProperty(c => c.Result, (string?)null), ct) == 1;

    public async Task<bool> TryCompleteAsync(int commandId, int attempt, CommandOutcome outcome, CancellationToken ct)
    {
        string status = outcome.Succeeded ? CommandStatus.Succeeded : CommandStatus.Failed;
        return await OwnedAttempt(commandId, attempt)
            .ExecuteUpdateAsync(update => update
                .SetProperty(c => c.Status, status)
                .SetProperty(c => c.Result, outcome.Result)
                .SetProperty(c => c.CompletedAt, c => DateTimeOffset.UtcNow), ct) == 1;
    }

    public async Task<bool> TryReleaseForRetryAsync(int commandId, int attempt, CancellationToken ct) =>
        await OwnedAttempt(commandId, attempt).Where(c => c.Attempts < MaxAttempts)
            .ExecuteUpdateAsync(update => update.SetProperty(c => c.Status, CommandStatus.Queued), ct) == 1;

    public async Task<bool> TryFailExhaustedAsync(int commandId, int attempts, CancellationToken ct) =>
        await Claimable(commandId, attempts).Where(c => c.Attempts >= MaxAttempts)
            .ExecuteUpdateAsync(update => update
                .SetProperty(c => c.Status, CommandStatus.Failed)
                .SetProperty(c => c.Result, "Processing attempts exhausted before a result was saved.")
                .SetProperty(c => c.CompletedAt, c => DateTimeOffset.UtcNow), ct) == 1;

    internal IQueryable<MeterCommand> Claimable(int commandId, int attempts) =>
        db.MeterCommands.Where(c => c.MeterCommandId == commandId && c.Attempts == attempts &&
            (c.Status == CommandStatus.Pending || c.Status == CommandStatus.Queued ||
             c.Status == CommandStatus.Processing &&
             (c.StartedAt == null || c.StartedAt <= DateTimeOffset.UtcNow.AddSeconds(-LeaseSeconds))));

    // Attempts is the ownership token and grows on every claim, including recovery.
    private IQueryable<MeterCommand> OwnedAttempt(int commandId, int attempt) =>
        db.MeterCommands.Where(c => c.MeterCommandId == commandId && c.Status == CommandStatus.Processing &&
            c.Attempts == attempt);

    internal static bool IsDatabaseFailure(Exception ex) => ex is DbException or TimeoutException
        or InvalidOperationException { InnerException: DbException or TimeoutException };
}
