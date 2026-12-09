using Mdms.Contracts.Readings;

namespace Mdms.Simulator;

internal sealed record ReadingSample(IngestReading? Reading, string Condition);

internal sealed class ReadingGenerator(SimulatorOptions options, Random random)
{
    public const decimal MaxRegisterKwh = 999_999_999.999m; // D1.1 numeric(12,3) range
    private static readonly TimeSpan IndiaOffset = TimeSpan.FromMinutes(330);

    public ReadingSample Generate(MeterSimulationState state, DateTimeOffset time)
    {
        var now = new DateTimeOffset(time.UtcTicks - time.UtcTicks % 10, TimeSpan.Zero);
        if (now <= state.LastSimulatedAt || now <= state.LastConfirmedReadAt)
            return new(null, "Waiting for UTC clock to advance past the meter timestamp");

        TimeSpan elapsed = now - state.LastSimulatedAt;
        state.LastSimulatedAt = now;
        if (state.LastConfirmedReadAt is null)
            return Sample(state, now, "Baseline");

        decimal power = NominalPowerKw(state.Meter.TariffCategory, now) * (0.9m + Roll() * 0.2m);
        string condition = "Normal";
        if (StartDemo(state, SimulationScenario.Spike) || (options.Scenario == SimulationScenario.Random && Roll() < options.SpikeProbability))
        {
            power *= 3m + Roll() * 2m;
            condition = "Spike";
        }
        else if (options.Scenario == SimulationScenario.Low || (options.Scenario == SimulationScenario.Random && Roll() < options.LowProbability))
        {
            power *= 0.05m;
            condition = "Low";
        }

        decimal register = state.RegisterKwh + EnergyKwh(power, elapsed);
        if (register > MaxRegisterKwh)
        {
            state.Paused = true;
            return new(null, "Register limit reached; meter paused");
        }
        state.RegisterKwh = register;

        if (state.GapUntil is { } gapEnd)
        {
            if (now < gapEnd) return new(null, "Communication gap");
            state.GapUntil = null;
            return Sample(state, now, $"Communication resumed ({condition})");
        }
        if (StartDemo(state, SimulationScenario.Gap) || (options.Scenario == SimulationScenario.Random && Roll() < options.GapProbability))
        {
            state.GapUntil = now + options.GapDuration;
            return new(null, "Communication gap started");
        }
        return Sample(state, now, condition);
    }

    public static decimal EnergyKwh(decimal powerKw, TimeSpan elapsed) =>
        powerKw * elapsed.Ticks / TimeSpan.TicksPerHour;

    public static decimal NominalPowerKw(string tariffCategory, DateTimeOffset time)
    {
        decimal basePower = tariffCategory switch
        {
            "Commercial" => 3.5m,
            "Industrial" => 12m,
            _ => 0.95m, // Domestic
        };
        decimal load = time.ToOffset(IndiaOffset).Hour switch
        {
            < 6 => 0.30m,
            < 10 => 1.25m,
            < 17 => 0.85m,
            < 22 => 1.45m,
            _ => 0.55m,
        };
        return basePower * load;
    }

    private decimal Roll() => (decimal)random.NextDouble();

    private bool StartDemo(MeterSimulationState state, SimulationScenario scenario)
    {
        if (state.DemoStarted || options.Scenario != scenario) return false;
        state.DemoStarted = true;
        return true;
    }

    private static ReadingSample Sample(MeterSimulationState state, DateTimeOffset now, string condition) =>
        new(new IngestReading
        {
            MeterId = state.Meter.MeterId,
            ReadAt = now,
            RegisterKwh = decimal.Round(state.RegisterKwh, 3, MidpointRounding.AwayFromZero),
        }, condition);
}
