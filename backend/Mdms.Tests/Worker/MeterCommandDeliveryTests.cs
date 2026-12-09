using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Text;
using Mdms.Data.Entities;
using Mdms.Messaging.MeterCommands;
using Mdms.Worker.MeterCommands;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;

namespace Mdms.Tests.Worker;

public sealed class MeterCommandDeliveryTests
{
    private const int Id = 42;
    private static readonly CommandOutcome Success = new(true, "Reachable (simulated).");

    [Theory]
    [InlineData(CommandStatus.Pending)]
    [InlineData(CommandStatus.Queued)]
    public async Task Delivery_claims_a_pending_or_queued_command(string status)
    {
        var store = new ScriptedStore(status);
        var handler = new ScriptedHandler();
        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(0, Assert.Single(store.Claims));
        Assert.Equal(1, Assert.Single(store.CompletionAttempts));
        Assert.Equal(1, handler.Calls);
    }

    [Theory]
    [InlineData(CommandStatus.Succeeded)]
    [InlineData(CommandStatus.Failed)]
    public async Task Terminal_delivery_does_not_change_attempts_or_result(string status)
    {
        var store = new ScriptedStore(status, 2) { Result = "Original" };
        var handler = new ScriptedHandler();
        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(2, store.Snapshot!.Attempts);
        Assert.Equal("Original", store.Result);
        Assert.Empty(store.Claims);
        Assert.Empty(store.CompletionAttempts);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Interrupted_attempt_runs_only_if_the_store_grants_recovery()
    {
        var store = new ScriptedStore(CommandStatus.Processing, 1) { AllowClaim = false };
        var handler = new ScriptedHandler();
        Assert.Equal(DeliveryDecision.Retry, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(0, handler.Calls);

        store.AllowClaim = true;
        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(2, Assert.Single(store.CompletionAttempts));
    }

    [Fact]
    public async Task Exhausted_processing_command_waits_for_the_lease_then_fails_without_a_fourth_attempt()
    {
        var store = new ScriptedStore(CommandStatus.Processing, 3) { AllowExhaustedFailure = false };
        var handler = new ScriptedHandler();
        Assert.Equal(DeliveryDecision.Retry, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));

        store.AllowExhaustedFailure = true;
        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(CommandStatus.Failed, store.Snapshot!.Status);
        Assert.Equal(3, store.Snapshot.Attempts);
        Assert.Empty(store.Claims);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Transient_errors_retry_from_the_persisted_attempt_and_stop_at_three()
    {
        var store = new ScriptedStore(CommandStatus.Pending);
        var handler = new ScriptedHandler(_ => throw new TimeoutException("Internal exception text"));
        for (int attempt = 1; attempt <= 2; attempt++)
        {
            // A new processor on every iteration models a restart with the same persisted command.
            Assert.Equal(DeliveryDecision.Retry, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
            Assert.Equal((CommandStatus.Queued, attempt), (store.Snapshot!.Status, store.Snapshot.Attempts));
            Assert.Null(store.Result);
        }

        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal((CommandStatus.Failed, 3), (store.Snapshot!.Status, store.Snapshot.Attempts));
        Assert.Equal(new[] { 1, 2 }, store.Releases);
        Assert.Equal("Processing failed after three attempts.", store.Result);
        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(3, handler.Calls);
    }

    [Fact]
    public async Task Unexpected_handler_exception_fails_safely_without_retrying()
    {
        var store = new ScriptedStore(CommandStatus.Pending);
        var handler = new ScriptedHandler(_ => throw new InvalidOperationException("Internal exception text"));
        Assert.Equal(DeliveryDecision.Acknowledge, await Processor(store, handler).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal("The meter command could not be processed.", store.Result);
        Assert.Empty(store.Releases);
        Assert.Equal(1, store.Snapshot!.Attempts);
    }

    [Fact]
    public async Task Stale_completion_is_not_acknowledged()
    {
        var store = new ScriptedStore(CommandStatus.Processing, 1) { AllowCompletion = false };
        Assert.Equal(DeliveryDecision.Retry, await Processor(store, new ScriptedHandler()).ProcessAsync(Id, CancellationToken.None));
        Assert.Equal(2, Assert.Single(store.CompletionAttempts));
        Assert.Null(store.Result);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Ack_waits_for_the_successful_or_failed_result_to_be_saved(bool succeeded)
    {
        var saving = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var commit = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var outcome = new CommandOutcome(succeeded, succeeded ? Success.Result : "Unreachable (simulated).");
        var store = new ScriptedStore(CommandStatus.Queued)
        {
            BeforeComplete = ct =>
            {
                saving.SetResult();
                return commit.Task.WaitAsync(ct);
            },
        };
        var handler = new ScriptedHandler(_ => Task.FromResult(outcome));
        using var services = BuildServices(store, handler);
        using var consumer = Consumer(services);
        var channel = NewChannel(out var proxy);

        var processing = consumer.HandleDeliveryAsync(channel, 99, Id, CancellationToken.None);
        await saving.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Empty(proxy.Settlements);
        Assert.Equal(CommandStatus.Processing, store.Snapshot!.Status);

        commit.SetResult();
        await processing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal((nameof(IChannel.BasicAckAsync), 99UL, false), Assert.Single(proxy.Settlements));
        Assert.Equal(succeeded ? CommandStatus.Succeeded : CommandStatus.Failed, store.Snapshot.Status);
        Assert.Equal(outcome.Result, store.Result);
        Assert.Empty(store.Releases);
    }

    [Fact]
    public async Task Database_failure_never_acks_the_delivery_and_shutdown_leaves_the_claim_recoverable()
    {
        var store = new ScriptedStore(CommandStatus.Pending)
        {
            BeforeComplete = _ => Task.FromException(new Npgsql.NpgsqlException("Simulated database outage")),
        };
        var logger = new ObservedLogger<MeterCommandConsumer>("remains unacknowledged");
        using var services = BuildServices(store, new ScriptedHandler());
        using var consumer = Consumer(services, logger);
        using var cancellation = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var channel = NewChannel(out var proxy);

        var processing = consumer.HandleDeliveryAsync(channel, 99, Id, cancellation.Token);
        await logger.Observed.Task.WaitAsync(TimeSpan.FromSeconds(5));
        cancellation.Cancel();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => processing);
        Assert.Empty(proxy.Settlements);
        Assert.Equal(CommandStatus.Processing, store.Snapshot!.Status);
        Assert.Equal(1, store.Snapshot.Attempts);
        Assert.Null(store.Result);
    }

    [Fact]
    public async Task Redelivery_after_failed_ack_picks_up_the_committed_terminal_result()
    {
        var store = new ScriptedStore(CommandStatus.Pending);
        var handler = new ScriptedHandler();
        using var services = BuildServices(store, handler);
        using var consumer = Consumer(services);
        var broken = NewChannel(out var failing);
        failing.FailAck = true;

        await Assert.ThrowsAsync<IOException>(() => consumer.HandleDeliveryAsync(broken, 99, Id, CancellationToken.None));
        Assert.Equal(CommandStatus.Succeeded, store.Snapshot!.Status);

        var newChannel = NewChannel(out var redelivered);
        await consumer.HandleDeliveryAsync(newChannel, 1, Id, CancellationToken.None);
        Assert.Equal((nameof(IChannel.BasicAckAsync), 1UL, false), Assert.Single(redelivered.Settlements));
        Assert.Equal(1, handler.Calls);
        Assert.Equal(1, store.Snapshot.Attempts);
    }

    [Theory]
    [InlineData("{\"meterCommandId\":42}", 42)]
    [InlineData("{\"meterCommandId\":0}", null)]
    [InlineData("{\"meterCommandId\":-1}", null)]
    [InlineData("{\"meterCommandId\":\"invalid\"}", null)]
    [InlineData("{\"meterCommandId\":2147483648}", null)]
    [InlineData("{}", null)]
    [InlineData("null", null)]
    [InlineData("{", null)]
    public void Shared_message_body_is_validated(string body, int? expected) =>
        Assert.Equal(expected, MeterCommandConsumer.ReadCommandId(Encoding.UTF8.GetBytes(body)));

    [Theory]
    [InlineData(null)]
    [InlineData(Id)]
    public async Task Malformed_or_missing_command_is_rejected_without_requeue(int? commandId)
    {
        var store = new ScriptedStore(CommandStatus.Pending) { Snapshot = null };
        var handler = new ScriptedHandler();
        using var services = BuildServices(store, handler);
        using var consumer = Consumer(services);
        var channel = NewChannel(out var proxy);

        await consumer.HandleDeliveryAsync(channel, 99, commandId, CancellationToken.None);
        Assert.Equal((nameof(IChannel.BasicRejectAsync), 99UL, false), Assert.Single(proxy.Settlements));
        Assert.Empty(store.Claims);
        Assert.Equal(0, handler.Calls);
    }

    [Fact]
    public async Task Connection_failure_keeps_the_worker_running_until_cancellation()
    {
        // A loopback TCP listener that never sends an AMQP handshake.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var logger = new ObservedLogger<MeterCommandConsumer>("Reconnecting.");
        using var services = BuildServices(new ScriptedStore(CommandStatus.Pending), new ScriptedHandler());
        using var consumer = new MeterCommandConsumer(Options.Create(new RabbitMqOptions
        {
            Host = "127.0.0.1", Port = ((IPEndPoint)listener.LocalEndpoint).Port,
            Username = "test", Password = "test", ConnectTimeoutSeconds = 1,
        }), services.GetRequiredService<IServiceScopeFactory>(), TimeProvider.System, logger);
        using var shutdown = new CancellationTokenSource(TimeSpan.FromSeconds(15));

        await consumer.StartAsync(shutdown.Token);
        try
        {
            await logger.Observed.Task.WaitAsync(TimeSpan.FromSeconds(10), shutdown.Token);
            Assert.False(consumer.ExecuteTask!.IsCompleted);
        }
        finally
        {
            await consumer.StopAsync(shutdown.Token);
        }
    }

    private static MeterCommandProcessor Processor(ScriptedStore store, ScriptedHandler handler) =>
        new(store, handler, TimeProvider.System, NullLogger<MeterCommandProcessor>.Instance);

    private static ServiceProvider BuildServices(ScriptedStore store, ScriptedHandler handler) =>
        new ServiceCollection().AddScoped(_ => Processor(store, handler)).BuildServiceProvider();

    private static MeterCommandConsumer Consumer(ServiceProvider services, ILogger<MeterCommandConsumer>? logger = null) =>
        new(Options.Create(new RabbitMqOptions()), services.GetRequiredService<IServiceScopeFactory>(),
            TimeProvider.System, logger ?? NullLogger<MeterCommandConsumer>.Instance);

    private static IChannel NewChannel(out SettlementChannel proxy)
    {
        var channel = DispatchProxy.Create<IChannel, SettlementChannel>();
        proxy = (SettlementChannel)channel;
        return channel;
    }

    public class SettlementChannel : DispatchProxy
    {
        public bool FailAck { get; set; }
        public List<(string Method, ulong Tag, bool Flag)> Settlements { get; } = [];

        protected override object? Invoke(MethodInfo? method, object?[]? args)
        {
            if (method?.Name is not (nameof(IChannel.BasicAckAsync) or nameof(IChannel.BasicRejectAsync)))
                throw new NotSupportedException(method?.Name);
            if (FailAck && method.Name == nameof(IChannel.BasicAckAsync))
                return ValueTask.FromException(new IOException("Simulated broker disconnection."));

            Settlements.Add((method.Name, (ulong)args![0]!, (bool)args[1]!));
            return ValueTask.CompletedTask;
        }
    }

    private sealed class ScriptedHandler(Func<CancellationToken, Task<CommandOutcome>>? execute = null) : IMeterCommandHandler
    {
        public int Calls { get; private set; }

        public Task<CommandOutcome> ExecuteAsync(CommandSnapshot command, CancellationToken ct)
        {
            Calls++;
            return execute?.Invoke(ct) ?? Task.FromResult(Success);
        }
    }

    private sealed class ScriptedStore(string status, int attempts = 0) : IMeterCommandStore
    {
        public CommandSnapshot? Snapshot { get; set; } = new(status, attempts, 11, CommandType.Ping, null);
        public string? Result { get; set; }
        public bool AllowClaim { get; set; } = true;
        public bool AllowCompletion { get; init; } = true;
        public bool AllowExhaustedFailure { get; set; } = true;
        public Func<CancellationToken, Task>? BeforeComplete { get; init; }
        public List<int> Claims { get; } = [];
        public List<int> Releases { get; } = [];
        public List<int> CompletionAttempts { get; } = [];

        public Task<CommandSnapshot?> FindAsync(int commandId, CancellationToken ct) => Task.FromResult(Snapshot);

        public Task<bool> TryClaimAsync(int commandId, int priorAttempts, CancellationToken ct)
        {
            Claims.Add(priorAttempts);
            if (AllowClaim) Snapshot = Snapshot! with { Status = CommandStatus.Processing, Attempts = priorAttempts + 1 };
            return Task.FromResult(AllowClaim);
        }

        public async Task<bool> TryCompleteAsync(int commandId, int attempt, CommandOutcome outcome, CancellationToken ct)
        {
            CompletionAttempts.Add(attempt);
            if (BeforeComplete is not null) await BeforeComplete(ct);
            if (!AllowCompletion) return false;
            Result = outcome.Result;
            Snapshot = Snapshot! with { Status = outcome.Succeeded ? CommandStatus.Succeeded : CommandStatus.Failed };
            return true;
        }

        public Task<bool> TryReleaseForRetryAsync(int commandId, int attempt, CancellationToken ct)
        {
            Releases.Add(attempt);
            Snapshot = Snapshot! with { Status = CommandStatus.Queued };
            return Task.FromResult(true);
        }

        public Task<bool> TryFailExhaustedAsync(int commandId, int attempts, CancellationToken ct)
        {
            if (AllowExhaustedFailure) Snapshot = Snapshot! with { Status = CommandStatus.Failed };
            return Task.FromResult(AllowExhaustedFailure);
        }
    }

    private sealed class ObservedLogger<T>(string fragment) : ILogger<T>
    {
        public TaskCompletionSource Observed { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public bool IsEnabled(LogLevel level) => true;
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public void Log<TState>(LogLevel level, EventId id, TState state, Exception? error, Func<TState, Exception?, string> format)
        {
            if (format(state, error).Contains(fragment, StringComparison.Ordinal)) Observed.TrySetResult();
        }
    }
}
