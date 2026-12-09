using System.Threading.Channels;
using Mdms.Data.Entities;
using Microsoft.Extensions.Options;

namespace Mdms.Api.Features.Alerts;

public sealed class HighConsumptionWorkQueue(IOptions<HighConsumptionOptions> options)
{
    private const int Capacity = 1024;
    private readonly Lock gate = new();
    private readonly HashSet<MeterAlertDay> pending = [];
    private readonly Channel<MeterAlertDay> queue = Channel.CreateBounded<MeterAlertDay>(new BoundedChannelOptions(Capacity)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.Wait,
    });
    private long dropped;

    public void Publish(IReadOnlyList<MeterReading> committed)
    {
        if (!options.Value.Enabled || committed.Count == 0) return;

        lock (gate)
        {
            foreach (var reading in committed)
            {
                var key = new MeterAlertDay(reading.MeterId, MeterAlertDay.DateInIst(reading.ReadAt));
                if (!pending.Add(key)) continue;
                if (queue.Writer.TryWrite(key)) continue;

                // The recovery scan revisits dropped keys within its rolling lookback.
                pending.Remove(key);
                dropped++;
            }
        }
    }

    internal ValueTask<bool> WaitAsync(CancellationToken ct) => queue.Reader.WaitToReadAsync(ct);

    internal List<MeterAlertDay> TakeBatch(int limit)
    {
        var batch = new List<MeterAlertDay>(limit);
        lock (gate)
        {
            while (batch.Count < limit && queue.Reader.TryRead(out var key))
            {
                pending.Remove(key);
                batch.Add(key);
            }
        }
        return batch;
    }

    internal long TakeDroppedCount()
    {
        lock (gate)
        {
            long count = dropped;
            dropped = 0;
            return count;
        }
    }
}
