using System.Data.Common;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.MeterCommands;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.MeterCommands;

public sealed class MeterCommandDispatch(
    MdmsDbContext db, IMeterCommandPublisher publisher, ILogger<MeterCommandDispatch> logger)
{
    // The same predicate governs retry selection and the atomic update after a confirmation.
    private IQueryable<MeterCommand> Pending => db.MeterCommands.Where(c => c.Status == CommandStatus.Pending);

    public async Task DispatchAsync(IEnumerable<int> ids, CancellationToken ct)
    {
        using var budget = CancellationTokenSource.CreateLinkedTokenSource(ct);
        budget.CancelAfter(TimeSpan.FromSeconds(15));

        foreach (var id in ids)
        {
            try
            {
                if (!await publisher.TryPublishAsync(id, budget.Token)) return;

                await Pending.Where(c => c.MeterCommandId == id)
                    .ExecuteUpdateAsync(c => c.SetProperty(command => command.Status, CommandStatus.Queued), budget.Token);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning("Dispatch time limit reached while sending meter command {CommandId}.", id);
                return;
            }
            catch (Exception ex) when (IsDatabaseFailure(ex))
            {
                logger.LogWarning("Dispatch stopped at meter command {CommandId} ({FailureType}). Pending commands will be retried.",
                    id, ex.GetType().Name);
                return;
            }
        }
    }

    internal static bool IsDatabaseFailure(Exception ex) => ex is DbException or TimeoutException
        or InvalidOperationException { InnerException: DbException or TimeoutException };

    internal Task<int[]> GetPendingIdsAsync(DateTimeOffset cutoff, int limit, CancellationToken ct) =>
        Pending.Where(c => c.CreatedAt <= cutoff)
            .OrderBy(c => c.MeterCommandId)
            .Select(c => c.MeterCommandId)
            .Take(limit)
            .ToArrayAsync(ct);
}
