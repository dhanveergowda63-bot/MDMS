using System.Globalization;
using Mdms.Contracts.Readings;

namespace Mdms.Simulator;

internal enum SimulationScenario
{
    Random,
    Normal,
    Spike,
    Low,
    Gap
}

internal sealed class SimulatorOptions
{
    private static readonly Dictionary<string, string> EnvironmentKeys = new(StringComparer.Ordinal)
    {
        ["--api-url"] = "ApiBaseUrl",
        ["--interval-seconds"] = "IntervalSeconds",
        ["--meter-ids"] = "MeterIds",
        ["--meter-numbers"] = "MeterNumbers",
        ["--max-meters"] = "MaxMeters",
        ["--spike-probability"] = "SpikeProbability",
        ["--gap-probability"] = "GapProbability",
        ["--gap-seconds"] = "GapDurationSeconds",
        ["--low-probability"] = "LowConsumptionProbability",
        ["--seed"] = "RandomSeed",
        ["--cycles"] = "MaxCycles",
        ["--timeout-seconds"] = "RequestTimeoutSeconds",
        ["--scenario"] = "Scenario",
    };

    public const string Usage = """
        MDMS Meter Simulator
        dotnet run --project tools/Mdms.Simulator -- [options]

          --meter-ids <id,id>           Select active numeric meter IDs
          --meter-numbers <number,...>  Select active meter numbers
          --all-meters                  Refresh active meter selection every minute
          --max-meters <1-5000>          Meter limit (25)
          --api-url <origin>            API origin (http://localhost:5184)
          --interval-seconds <10-30>     Time between cycles (20)
          --timeout-seconds <1-120>      Timeout per HTTP attempt (15)
          --spike-probability <0-1>      Spike chance per interval (0.02)
          --low-probability <0-1>        Low load chance per interval (0.03)
          --gap-probability <0-1>        Chance to start a gap per interval (0.01)
          --gap-seconds <10-3600>        Gap duration (60)
          --scenario <random|normal|spike|low|gap>
          --seed <int>                   Optional random seed
          --cycles <positive integer>    Optional run limit
          --dry-run                      Preview readings (default)
          --live                         Submit readings to the API

        Supply the secret in the Simulator__ApiKey environment variable.
        All-meter live operation stops if the active inventory exceeds --max-meters.
        See README.md for the environment equivalents and isolated test procedure.
        """;

    public required Uri ApiUrl { get; init; }
    public required string ApiKey { get; init; }
    public required TimeSpan Interval { get; init; }
    public required TimeSpan RequestTimeout { get; init; }
    public required int[] MeterIds { get; init; }
    public required string[] MeterNumbers { get; init; }
    public bool AllMeters { get; init; }
    public int MaxMeters { get; init; }
    public decimal SpikeProbability { get; init; }
    public decimal LowProbability { get; init; }
    public decimal GapProbability { get; init; }
    public TimeSpan GapDuration { get; init; }
    public SimulationScenario Scenario { get; init; }
    public int? Seed { get; init; }
    public int? MaxCycles { get; init; }
    public bool DryRun { get; init; }

    public static SimulatorOptions Parse(string[] args)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        var flags = new HashSet<string>(StringComparer.Ordinal);
        for (int i = 0; i < args.Length; i++)
        {
            string option = args[i];
            if (option is "--all-meters" or "--live" or "--dry-run")
            {
                if (!flags.Add(option)) throw new ArgumentException($"Specify {option} only once.");
                continue;
            }

            if (!EnvironmentKeys.ContainsKey(option))
                throw new ArgumentException("Unknown simulator option. Use --help for the supported arguments.");
            if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                throw new ArgumentException($"Supply a value for {option}.");
            if (!values.TryAdd(option, args[++i]))
                throw new ArgumentException($"Specify {option} only once.");
        }

        string? Read(string option) => values.GetValueOrDefault(option) ?? ReadEnvironment(EnvironmentKeys[option]);
        int Number(string option, int fallback, int min, int max) =>
            Read(option) is { } raw ? ParseInteger(option, raw, min, max) : fallback;
        int? OptionalNumber(string option, int min) =>
            Read(option) is { } raw ? ParseInteger(option, raw, min, int.MaxValue) : null;
        decimal Probability(string option, decimal fallback) =>
            Read(option) is { } raw ? ParseProbability(option, raw) : fallback;

        if (!Uri.TryCreate(Read("--api-url") ?? "http://localhost:5184", UriKind.Absolute, out var apiUrl) ||
            (apiUrl.Scheme != Uri.UriSchemeHttps && !(apiUrl.Scheme == Uri.UriSchemeHttp && apiUrl.IsLoopback)) ||
            apiUrl.AbsolutePath != "/" || apiUrl.UserInfo.Length + apiUrl.Query.Length + apiUrl.Fragment.Length > 0)
        {
            throw new ArgumentException("Use a plain HTTPS API origin, or an HTTP origin on loopback.");
        }

        string? key = ReadEnvironment("ApiKey");
        if (string.IsNullOrEmpty(key) || key.Any(character => character is < '!' or > '~' or ','))
            throw new ArgumentException("Supply a valid Simulator__ApiKey environment variable.");

        var ids = Split(Read("--meter-ids")).Select(id => ParseInteger("--meter-ids", id, 1, int.MaxValue)).Distinct().ToArray();
        var numbers = Split(Read("--meter-numbers")).Select(number => number.ToUpperInvariant()).Distinct().ToArray();
        if (numbers.Any(number => number.Length == 0 || number.Length > SimulatorMetersQuery.MaxMeterNumberLength || number.Any(char.IsControl)))
            throw new ArgumentException($"Supply meter numbers of 1 to {SimulatorMetersQuery.MaxMeterNumberLength} characters.");

        bool allMeters = flags.Contains("--all-meters") || ReadBooleanEnvironment("AllMeters");
        int maxMeters = Number("--max-meters", 25, 1, 5000);
        int selectorCount = ids.Length + numbers.Length;
        if (allMeters == (selectorCount > 0))
            throw new ArgumentException("Choose explicit meter IDs or numbers, or enable --all-meters by itself.");
        if (selectorCount > maxMeters)
            throw new ArgumentException("The number of explicit meter selectors exceeds --max-meters.");
        if (flags.Contains("--live") && flags.Contains("--dry-run"))
            throw new ArgumentException("Choose --live or --dry-run.");

        var scenario = (Read("--scenario") ?? "random").ToLowerInvariant() switch
        {
            "random" => SimulationScenario.Random,
            "normal" => SimulationScenario.Normal,
            "spike" => SimulationScenario.Spike,
            "low" => SimulationScenario.Low,
            "gap" => SimulationScenario.Gap,
            _ => throw new ArgumentException("Use random, normal, spike, low or gap for --scenario.")
        };

        return new SimulatorOptions
        {
            ApiUrl = apiUrl,
            ApiKey = key,
            Interval = TimeSpan.FromSeconds(Number("--interval-seconds", 20, 10, 30)),
            RequestTimeout = TimeSpan.FromSeconds(Number("--timeout-seconds", 15, 1, 120)),
            MeterIds = ids,
            MeterNumbers = numbers,
            AllMeters = allMeters,
            MaxMeters = maxMeters,
            SpikeProbability = Probability("--spike-probability", 0.02m),
            LowProbability = Probability("--low-probability", 0.03m),
            GapProbability = Probability("--gap-probability", 0.01m),
            GapDuration = TimeSpan.FromSeconds(Number("--gap-seconds", 60, 10, 3600)),
            Seed = OptionalNumber("--seed", int.MinValue),
            MaxCycles = OptionalNumber("--cycles", 1),
            Scenario = scenario,
            DryRun = !flags.Contains("--live"),
        };
    }

    private static string? ReadEnvironment(string key) => Environment.GetEnvironmentVariable("Simulator__" + key);

    private static bool ReadBooleanEnvironment(string key) => ReadEnvironment(key) switch
    {
        null => false,
        string raw when bool.TryParse(raw, out bool value) => value,
        _ => throw new ArgumentException($"Use true or false for Simulator__{key}."),
    };

    private static string[] Split(string? value) => value is null ? [] : value.Split(',', StringSplitOptions.TrimEntries);

    private static int ParseInteger(string option, string raw, int min, int max)
    {
        if (!int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out int value) || value < min || value > max)
            throw new ArgumentException($"{option} must contain an integer from {min} to {max}.");
        return value;
    }

    private static decimal ParseProbability(string option, string raw)
    {
        if (!decimal.TryParse(raw, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value) || value is < 0m or > 1m)
            throw new ArgumentException($"{option} must be a decimal from 0 to 1.");
        return value;
    }
}
