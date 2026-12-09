using System.Net;
using System.Net.Http.Json;
using Mdms.Contracts.Readings;
using Mdms.Simulator;

namespace Mdms.Tests.Simulator;

public class MeterSimulatorTests
{
    private static readonly DateTimeOffset Start = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task All_meter_cycle_discovers_multiple_pages_and_submits_at_most_500_readings_per_batch()
    {
        var clock = new AdvancingClock();
        var discovery = new Queue<(int After, SimulatorMetersPage Page)>(
        [
            (0, new(Enumerable.Range(1, 200).Select(Meter).ToArray(), 200)),
            (200, new(Enumerable.Range(201, 200).Select(Meter).ToArray(), 400)),
            (400, new(Enumerable.Range(401, 101).Select(Meter).ToArray(), null)),
        ]);
        var batches = new List<int>();
        using var client = Client(async (request, ct) =>
        {
            if (request.Method == HttpMethod.Get)
            {
                var (after, page) = discovery.Dequeue();
                Assert.Contains($"afterMeterId={after}&", request.RequestUri!.Query);
                return Response(page);
            }

            Assert.Empty(discovery);
            var readings = (await request.Content!.ReadFromJsonAsync<IngestReadingsRequest>(ct))!.Readings;
            batches.Add(readings.Length);
            return Response(Accept(readings));
        });
        using var log = new StringWriter();
        var simulator = Simulator(client, clock, log, Settings(maxMeters: 600, cycles: 1));

        Assert.Equal(0, await simulator.RunAsync(CancellationToken.None));

        Assert.Equal(new[] { 500, 1 }, batches);
        Assert.Contains("Cycle 1 | Generated 501 | Submitted 501 | Accepted 501 | Skipped 0 | Rejected 0", log.ToString());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Over_limit_inventory_stops_live_writes_and_reports_a_truncated_dry_run(bool dryRun)
    {
        using var log = new StringWriter();
        using var client = Client((request, _) =>
        {
            Assert.Equal(HttpMethod.Get, request.Method);
            return Task.FromResult(Response(new SimulatorMetersPage([Meter(1)], 1)));
        });
        var simulator = Simulator(client, new AdvancingClock(), log, Settings(maxMeters: 1, cycles: 1, dryRun));

        if (dryRun)
        {
            Assert.Equal(0, await simulator.RunAsync(CancellationToken.None));
            Assert.Contains("dry-run previews only the first 1 active meters", log.ToString());
            Assert.Contains("Generated 1 | Submitted 0", log.ToString());
        }
        else
        {
            var error = await Assert.ThrowsAsync<SimulatorApiException>(() => simulator.RunAsync(CancellationToken.None));
            Assert.Contains("before submitting", error.Message);
        }
    }

    [Fact]
    public async Task Discovery_refresh_keeps_the_running_register_removes_inactive_meters_and_adds_active_meters()
    {
        var clock = new AdvancingClock();
        var batches = new List<IngestReading[]>();
        int discoveries = 0;
        using var client = Client(async (request, ct) =>
        {
            if (request.Method == HttpMethod.Get)
            {
                if (++discoveries == 1)
                    return Response(new SimulatorMetersPage([Meter(1), Meter(2)], null));

                var last = Assert.Single(batches)[0];
                return Response(new SimulatorMetersPage([
                    Meter(1) with { LatestRegisterKwh = last.RegisterKwh, LatestReadAt = last.ReadAt },
                    Meter(3),
                ], null));
            }

            var readings = (await request.Content!.ReadFromJsonAsync<IngestReadingsRequest>(ct))!.Readings;
            batches.Add(readings.Select(reading => reading!).ToArray());
            return Response(Accept(readings));
        });

        Assert.Equal(0, await Simulator(client, clock, TextWriter.Null, Settings(cycles: 3)).RunAsync(CancellationToken.None));

        Assert.Equal(2, discoveries);
        Assert.Collection(batches,
            first => Assert.Equal(new int?[] { 1, 2 }, first.Select(r => r.MeterId)),
            second => Assert.Equal(1, Assert.Single(second).MeterId),
            third => Assert.Equal(new int?[] { 1, 3 }, third.Select(r => r.MeterId)));
        Assert.True(batches[0][0].RegisterKwh > 10m);
        Assert.True(batches[1][0].RegisterKwh > batches[0][0].RegisterKwh);
        Assert.True(batches[2][1].RegisterKwh > 10m);
    }

    [Fact]
    public void Refresh_preserves_unrounded_accumulation_and_preview_and_rebases_only_to_newer_valid_data()
    {
        var meter = Meter(1);
        var state = new MeterSimulationState(meter, Start) { RegisterKwh = 10.0001m, GapUntil = Start.AddMinutes(1) };
        var previous = new Dictionary<int, MeterSimulationState> { [1] = state };

        var result = MeterSimulator.RefreshInventory(previous, [meter], Start.AddSeconds(30), false, TextWriter.Null);
        Assert.Same(state, result[1]);
        Assert.Equal(10.0001m, state.RegisterKwh);
        Assert.Equal(Start.AddMinutes(1), state.GapUntil);

        var newer = meter with { LatestReadAt = Start.AddSeconds(15), LatestRegisterKwh = 10.2m };
        MeterSimulator.RefreshInventory(result, [newer], Start.AddSeconds(30), true, TextWriter.Null);
        Assert.Equal(10.0001m, state.RegisterKwh);
        MeterSimulator.RefreshInventory(result, [newer], Start.AddSeconds(30), false, TextWriter.Null);
        Assert.Equal(10.2m, state.RegisterKwh);
        Assert.Null(state.GapUntil);

        MeterSimulator.RefreshInventory(result, [meter], Start.AddSeconds(31), false, TextWriter.Null);
        Assert.True(state.Paused);
        Assert.Equal(10.2m, state.RegisterKwh);
    }

    [Fact]
    public async Task Uncertain_submissions_retry_identical_payloads_then_stop_without_advancing_to_another_cycle()
    {
        var payloads = new List<string>();
        using var client = Client(async (request, ct) =>
        {
            if (request.Method == HttpMethod.Get)
                return Response(new SimulatorMetersPage([Meter(1)], null));

            payloads.Add(await request.Content!.ReadAsStringAsync(ct));
            return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable);
        });
        using var log = new StringWriter();
        var simulator = Simulator(client, new AdvancingClock(), log, Settings(cycles: 2));

        await Assert.ThrowsAsync<SimulatorApiException>(() => simulator.RunAsync(CancellationToken.None));

        Assert.Equal(3, payloads.Count);
        Assert.Single(payloads.Distinct());
        Assert.Contains("Cycle 1 | Generated 1 | Submitted 1 | Accepted 0", log.ToString());
        Assert.DoesNotContain("Cycle 2", log.ToString());
    }

    [Fact]
    public async Task Cancellation_is_observed_without_further_submissions()
    {
        using var stop = new CancellationTokenSource();
        int writes = 0;
        using var client = Client((request, _) =>
        {
            if (request.Method == HttpMethod.Get)
                return Task.FromResult(Response(new SimulatorMetersPage([Meter(1)], null)));

            writes++;
            stop.Cancel();
            return Task.FromCanceled<HttpResponseMessage>(stop.Token);
        });
        var simulator = Simulator(client, new AdvancingClock(), TextWriter.Null, Settings(cycles: 2));

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => simulator.RunAsync(stop.Token));
        Assert.Equal(1, writes);
    }

    private static SimulatorMeter Meter(int id) => new(id, $"M-{id}", "Domestic", 10m, Start.AddMinutes(-1));

    private static SimulatorOptions Settings(int maxMeters = 25, int? cycles = null, bool dryRun = false) => new()
    {
        ApiUrl = new Uri("http://localhost:5184"),
        ApiKey = "test-only-simulator-key",
        Interval = TimeSpan.FromSeconds(30),
        RequestTimeout = TimeSpan.FromSeconds(10),
        MeterIds = [],
        MeterNumbers = [],
        AllMeters = true,
        MaxMeters = maxMeters,
        MaxCycles = cycles,
        DryRun = dryRun,
        Scenario = SimulationScenario.Normal,
    };

    private static MeterSimulator Simulator(HttpClient client, TimeProvider clock, TextWriter log, SimulatorOptions options) =>
        new(options, new ReadingApiClient(client, clock, log), new ReadingGenerator(options, new Random(42)), clock, log);

    private static HttpClient Client(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) =>
        new(new TestHandler(send)) { BaseAddress = new Uri("http://localhost:5184"), Timeout = Timeout.InfiniteTimeSpan };

    private static HttpResponseMessage Response<T>(T value) => new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };

    private static IngestReadingsResult Accept(IngestReading?[] readings) => new(readings.Length, readings.Length, 0, 0,
        readings.Select((reading, index) => new IngestReadingResult(
            index, reading!.MeterId, reading.ReadAt, IngestReadingStatus.Accepted, null)).ToArray());

    private sealed class TestHandler(Func<HttpRequestMessage, CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            send(request, cancellationToken);
    }

    private sealed class AdvancingClock : TimeProvider
    {
        private long ticks = Start.UtcTicks;

        public override DateTimeOffset GetUtcNow() => new(Interlocked.Read(ref ticks), TimeSpan.Zero);
        public override long GetTimestamp() => Interlocked.Read(ref ticks);
        public override long TimestampFrequency => TimeSpan.TicksPerSecond;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            Interlocked.Add(ref ticks, dueTime.Ticks);
            ThreadPool.QueueUserWorkItem(_ => callback(state));
            return CompletedTimer.Instance;
        }
    }

    private sealed class CompletedTimer : ITimer
    {
        public static readonly CompletedTimer Instance = new();
        public bool Change(TimeSpan dueTime, TimeSpan period) => false;
        public void Dispose() { }
        public ValueTask DisposeAsync() => ValueTask.CompletedTask;
    }
}
