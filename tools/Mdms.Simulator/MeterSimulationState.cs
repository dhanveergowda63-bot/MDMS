using Mdms.Contracts.Readings;

namespace Mdms.Simulator;

internal sealed class MeterSimulationState
{
    public SimulatorMeter Meter { get; private set; }
    public decimal RegisterKwh { get; set; }
    public DateTimeOffset LastSimulatedAt { get; set; }
    public DateTimeOffset? LastConfirmedReadAt { get; private set; }
    public decimal? LastConfirmedRegisterKwh { get; private set; }
    public DateTimeOffset? GapUntil { get; set; }
    public bool DemoStarted { get; set; }
    public bool Paused { get; set; }

    public MeterSimulationState(SimulatorMeter meter, DateTimeOffset start)
    {
        Meter = meter;
        Rebase(meter, start);
    }

    private void Rebase(SimulatorMeter meter, DateTimeOffset now)
    {
        Meter = meter;
        RegisterKwh = meter.LatestRegisterKwh ?? 0m;
        LastConfirmedReadAt = meter.LatestReadAt;
        LastConfirmedRegisterKwh = meter.LatestRegisterKwh;
        LastSimulatedAt = meter.LatestReadAt is { } latest && latest > now ? latest : now;
        GapUntil = null;
    }

    public bool TryRebase(SimulatorMeter meter, DateTimeOffset now)
    {
        if (meter.LatestReadAt is not { } timestamp || timestamp <= LastConfirmedReadAt ||
            meter.LatestRegisterKwh is not { } register || register < LastConfirmedRegisterKwh)
        {
            return false;
        }

        Rebase(meter, now);
        Paused = false;
        return true;
    }

    public bool Refresh(SimulatorMeter meter, DateTimeOffset now, bool dryRun)
    {
        Meter = meter;
        if (dryRun || (meter.LatestReadAt == LastConfirmedReadAt && meter.LatestRegisterKwh == LastConfirmedRegisterKwh))
            return true;
        if (TryRebase(meter, now)) return true;

        Paused = true;
        return false;
    }

    public void Confirm(IngestReading reading)
    {
        LastConfirmedReadAt = reading.ReadAt;
        LastConfirmedRegisterKwh = reading.RegisterKwh;
    }
}
