using Mdms.Simulator;

if (args.Length == 1 && args[0] is "--help" or "-h")
{
    Console.WriteLine(SimulatorOptions.Usage);
    return 0;
}

SimulatorOptions options;
try
{
    options = SimulatorOptions.Parse(args);
}
catch (ArgumentException error)
{
    Console.Error.WriteLine(error.Message);
    return 2;
}

using var shutdown = new CancellationTokenSource();
ConsoleCancelEventHandler cancel = (_, e) =>
{
    e.Cancel = true;
    shutdown.Cancel();
};
Console.CancelKeyPress += cancel;

using var http = new HttpClient(new HttpClientHandler
{
    AllowAutoRedirect = false,
    UseCookies = false,
    UseProxy = !options.ApiUrl.IsLoopback,
})
{
    BaseAddress = options.ApiUrl,
    Timeout = options.RequestTimeout,
    MaxResponseContentBufferSize = 2 * 1024 * 1024,
};
http.DefaultRequestHeaders.Add("X-Simulator-Api-Key", options.ApiKey);
var clock = TimeProvider.System;
var api = new ReadingApiClient(http, clock, Console.Out);
var generator = new ReadingGenerator(options, options.Seed is { } seed ? new Random(seed) : new Random());
var simulator = new MeterSimulator(options, api, generator, clock, Console.Out);

try
{
    return await simulator.RunAsync(shutdown.Token);
}
catch (OperationCanceledException) when (shutdown.IsCancellationRequested)
{
    Console.WriteLine("Simulator stopped.");
    return 0;
}
catch (SimulatorApiException error)
{
    Console.Error.WriteLine(error.Message);
    return 1;
}
finally
{
    simulator.PrintSummary();
    Console.CancelKeyPress -= cancel;
}
