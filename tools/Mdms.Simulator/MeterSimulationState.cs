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

    public void Rebase(SimulatorMeter meter, DateTimeOffset now)
    {
        Meter = meter;
        RegisterKwh = meter.LatestRegisterKwh ?? 0m;
        LastConfirmedReadAt = meter.LatestReadAt;
        LastConfirmedRegisterKwh = meter.LatestRegisterKwh;
        LastSimulatedAt = meter.LatestReadAt is { } latest && latest > now ? latest : now;
        GapUntil = null;
    }

    public void Confirm(IngestReading reading)
    {
        LastConfirmedReadAt = reading.ReadAt;
        LastConfirmedRegisterKwh = reading.RegisterKwh;
    }
}
