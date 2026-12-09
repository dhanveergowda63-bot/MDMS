using Mdms.Contracts.Readings;

namespace Mdms.Simulator;

internal sealed class MeterSimulator(SimulatorOptions options, ReadingApiClient api, ReadingGenerator generator,
    TimeProvider clock, TextWriter log)
{
    private static readonly TimeSpan InventoryRefreshInterval = TimeSpan.FromMinutes(1);
    private long cycles;
    private long generated;
    private long submitted;
    private long accepted;
    private long skipped;
    private long rejected;

    public async Task<int> RunAsync(CancellationToken ct)
    {
        log.WriteLine("MDMS Meter Simulator");
        log.WriteLine($"API: {options.ApiUrl} | Interval: {options.Interval.TotalSeconds:0} s | Mode: {(options.DryRun ? "Dry-run" : "Live")}");
        log.WriteLine($"Scope: {(options.AllMeters ? "All active meters (bounded)" : "Explicit selection")} | Limit: {options.MaxMeters} | Scenario: {options.Scenario}");

        var meters = await api.DiscoverAsync(options, ct);
        ReportMissingSelections(meters);
        log.WriteLine($"Selected active meters: {meters.Count}");
        if (!options.AllMeters && meters.Count == 0) return 1;

        var start = clock.GetUtcNow();
        var states = meters.ToDictionary(meter => meter.MeterId, meter => new MeterSimulationState(meter, start));
        long lastDiscovery = clock.GetTimestamp();
        var nextDelay = options.Interval;
        while (options.MaxCycles is null || cycles < options.MaxCycles)
        {
            await Task.Delay(nextDelay, clock, ct);
            long cycleStarted = clock.GetTimestamp();
            cycles++;
            if (options.AllMeters && clock.GetElapsedTime(lastDiscovery) >= InventoryRefreshInterval)
            {
                var active = await api.DiscoverAsync(options, ct);
                states = RefreshInventory(states, active, clock.GetUtcNow(), options.DryRun, log);
                lastDiscovery = clock.GetTimestamp();
                log.WriteLine($"Inventory refreshed | Selected {states.Count} active meter(s)");
            }

            var before = (generated, submitted, accepted, skipped, rejected);
            try
            {
                await RunCycleAsync(states, ct);
            }
            finally
            {
                log.WriteLine($"Cycle {cycles} | Generated {generated - before.generated} | Submitted {submitted - before.submitted} | Accepted {accepted - before.accepted} | Skipped {skipped - before.skipped} | Rejected {rejected - before.rejected}");
            }

            if (!options.AllMeters && states.Values.All(state => state.Paused))
            {
                log.WriteLine("No eligible meters remain in this run.");
                break;
            }

            // Keep the normal cadence. After a slow cycle, wait a full interval instead of catching up in bursts.
            var remainingInterval = options.Interval - clock.GetElapsedTime(cycleStarted);
            nextDelay = remainingInterval > TimeSpan.Zero ? remainingInterval : options.Interval;
        }
        return 0;
    }

    public void PrintSummary() =>
        log.WriteLine($"Summary | Cycles {cycles} | Generated {generated} | Submitted {submitted} | Accepted {accepted} | Skipped {skipped} | Rejected {rejected} | Unconfirmed {submitted - accepted - skipped - rejected}");

    internal static Dictionary<int, MeterSimulationState> RefreshInventory(
        IReadOnlyDictionary<int, MeterSimulationState> previous, IReadOnlyList<SimulatorMeter> active,
        DateTimeOffset now, bool dryRun, TextWriter log)
    {
        var states = new Dictionary<int, MeterSimulationState>(active.Count);
        foreach (var meter in active)
        {
            if (!previous.TryGetValue(meter.MeterId, out var state))
                state = new MeterSimulationState(meter, now);
            else if (!state.Refresh(meter, now, dryRun))
                log.WriteLine($"{meter.MeterNumber} | Paused; discovery conflicts with the last confirmed reading");

            states.Add(meter.MeterId, state);
        }
        return states;
    }

    private async Task RunCycleAsync(Dictionary<int, MeterSimulationState> states, CancellationToken ct)
    {
        var now = clock.GetUtcNow();
        var proposed = new List<Proposal>();
        foreach (var state in states.Values)
        {
            ct.ThrowIfCancellationRequested();
            if (state.Paused) continue;

            var sample = generator.Generate(state, now);
            string meter = state.Meter.MeterNumber;
            if (sample.Reading is not { } reading)
            {
                log.WriteLine($"[{now:HH:mm:ss} UTC] {meter} | {sample.Condition}");
                continue;
            }

            generated++;
            if (options.DryRun || !options.AllMeters)
            {
                string action = options.DryRun ? "Dry-run proposed" : "Generated";
                log.WriteLine(FormattableString.Invariant(
                    $"[{now:HH:mm:ss} UTC] {action} | {meter} | Register {reading.RegisterKwh:0.000} kWh | {sample.Condition}"));
            }
            if (options.DryRun)
                state.Confirm(reading);
            else
                proposed.Add(new(state, reading));
        }

        foreach (var batch in proposed.Chunk(IngestReadingsRequest.MaxBatchSize))
            await SubmitAsync(batch, states, ct);
    }

    private async Task SubmitAsync(Proposal[] batch, Dictionary<int, MeterSimulationState> states, CancellationToken ct)
    {
        ct.ThrowIfCancellationRequested();
        var readings = batch.Select(item => item.Reading).ToArray();
        submitted += batch.Length;
        log.WriteLine($"Submitting batch of {batch.Length} reading(s).");
        var outcome = await api.IngestAsync(readings, ct);
        accepted += outcome.Accepted;
        skipped += outcome.Skipped;
        rejected += outcome.Rejected;
        log.WriteLine($"Batch result | Accepted {outcome.Accepted} | Skipped {outcome.Skipped} | Rejected {outcome.Rejected}");
        var refresh = new List<MeterSimulationState>();

        foreach (var result in outcome.Results)
        {
            var proposal = batch[result.Index];
            bool duplicate = result.Status == IngestReadingStatus.Skipped && result.Reason == "Duplicate reading.";
            if (result.Status == IngestReadingStatus.Accepted || duplicate)
            {
                proposal.State.Confirm(proposal.Reading);
            }
            else if (options.AllMeters && result.Status == IngestReadingStatus.Skipped &&
                     result.Reason is "Meter is inactive." or "Meter was not found.")
            {
                states.Remove(proposal.State.Meter.MeterId);
            }
            else
            {
                refresh.Add(proposal.State);
            }

            if (result.Status != IngestReadingStatus.Accepted)
                log.WriteLine($"{proposal.State.Meter.MeterNumber} | {result.Status} | {OutcomeDescription(result, duplicate)}");
        }

        if (refresh.Count > 0) await ReconcileAsync(refresh, ct);
    }

    private async Task ReconcileAsync(List<MeterSimulationState> states, CancellationToken ct)
    {
        var latest = await api.FindMetersAsync(states.Select(state => state.Meter.MeterId).ToArray(), [], ct);
        foreach (var state in states)
        {
            if (latest.TryGetValue(state.Meter.MeterId, out var meter) && state.TryRebase(meter, clock.GetUtcNow()))
            {
                log.WriteLine($"{meter.MeterNumber} | Resumed from the latest persisted register");
            }
            else
            {
                state.Paused = true;
                log.WriteLine($"{state.Meter.MeterNumber} | Paused for this run; no eligible, newer reading with a non-decreasing register");
            }
        }
    }

    private void ReportMissingSelections(IReadOnlyList<SimulatorMeter> meters)
    {
        var matchedIds = meters.Select(meter => meter.MeterId).ToHashSet();
        var matchedNumbers = meters.Select(meter => meter.MeterNumber).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (int id in options.MeterIds.Where(id => !matchedIds.Contains(id)))
            log.WriteLine($"Meter ID {id} | No active match");
        foreach (string number in options.MeterNumbers.Where(number => !matchedNumbers.Contains(number)))
            log.WriteLine($"{number} | No active match");
    }

    private static string OutcomeDescription(IngestReadingResult result, bool duplicate) => result.Reason switch
    {
        _ when duplicate => "Already persisted with the same register",
        "Meter was not found." => "Meter was not found",
        "Meter is inactive." => "Meter is inactive",
        "Timestamp already has a different register value." => "Conflicting register at this timestamp",
        "Reading is older than the latest accepted reading." => "Out-of-order timestamp",
        "Register value decreased." => "Decreasing register",
        _ => "API declined the reading",
    };

    private sealed record Proposal(MeterSimulationState State, IngestReading Reading);
}
