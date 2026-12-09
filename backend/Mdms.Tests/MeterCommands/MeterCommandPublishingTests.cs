using System.Data.Common;
using System.Text;
using System.Text.Json;
using Mdms.Api.Features.MeterCommands;
using Mdms.Contracts.MeterCommands;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.MeterCommands;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.Logging.Abstractions;

namespace Mdms.Tests.MeterCommands;

public sealed class MeterCommandPublishingTests
{
    [Fact]
    public async Task Confirmed_commands_get_a_guarded_update_and_partial_failure_retries_the_same_id()
    {
        var sql = new QueueUpdateInterceptor();
        await using var db = PostgresWithoutNetwork(sql);
        var publisher = new ScriptedPublisher(true, false, true, true);
        var dispatch = new MeterCommandDispatch(db, publisher, NullLogger<MeterCommandDispatch>.Instance);

        await dispatch.DispatchAsync([101, 102, 103], CancellationToken.None);
        Assert.Equal(new[] { 101, 102 }, publisher.Attempts);
        Assert.Equal(101, Assert.Single(sql.Updates).Id);

        await dispatch.DispatchAsync([102, 103], CancellationToken.None);
        Assert.Equal(new[] { 101, 102, 102, 103 }, publisher.Attempts);
        Assert.Equal(new[] { 101, 102, 103 }, sql.Updates.Select(u => u.Id));
        Assert.All(sql.Updates, update =>
        {
            Assert.Matches("""(?s)UPDATE meter_commands AS \w+\s+SET status = 'Queued'\s+WHERE \w+\.status = 'Pending' AND \w+\.meter_command_id = @\w+""",
                update.Sql);
            Assert.DoesNotContain("attempts", update.Sql);
        });
    }

    [Fact]
    public async Task Failed_database_update_after_confirmation_leaves_the_id_eligible_for_republication()
    {
        var sql = new QueueUpdateInterceptor { FailFirstUpdate = true };
        await using var db = PostgresWithoutNetwork(sql);
        var publisher = new ScriptedPublisher(true, true);
        var dispatch = new MeterCommandDispatch(db, publisher, NullLogger<MeterCommandDispatch>.Instance);

        await dispatch.DispatchAsync([101, 102], CancellationToken.None);
        await dispatch.DispatchAsync([101], CancellationToken.None);

        Assert.Equal(new[] { 101, 101 }, publisher.Attempts);
        Assert.Equal(101, Assert.Single(sql.Updates).Id);
    }

    [Fact]
    public async Task Pending_recovery_is_bounded_and_ignores_fresh_and_later_states()
    {
        await using var db = new MdmsDbContext(new DbContextOptionsBuilder<MdmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        var cutoff = DateTimeOffset.UtcNow.AddSeconds(-30);
        db.MeterCommands.AddRange(
            TestCommand(1, CommandStatus.Processing, cutoff),
            TestCommand(2, CommandStatus.Succeeded, cutoff),
            TestCommand(3, CommandStatus.Failed, cutoff),
            TestCommand(4, CommandStatus.Queued, cutoff),
            TestCommand(5, CommandStatus.Pending, cutoff.AddSeconds(1)),
            TestCommand(6, CommandStatus.Pending, cutoff),
            TestCommand(7, CommandStatus.Pending, cutoff.AddSeconds(-1)));
        await db.SaveChangesAsync();
        var dispatch = new MeterCommandDispatch(db, new ScriptedPublisher(), NullLogger<MeterCommandDispatch>.Instance);

        Assert.Equal(new[] { 6 }, await dispatch.GetPendingIdsAsync(cutoff, 1, CancellationToken.None));
        Assert.Equal(new[] { 6, 7 }, await dispatch.GetPendingIdsAsync(cutoff, 100, CancellationToken.None));
    }

    [Fact]
    public void Queue_wire_contract_carries_only_the_persisted_command_id()
    {
        byte[] bytes = MeterCommandQueue.Serialize(42);
        Assert.Equal("{\"meterCommandId\":42}", Encoding.UTF8.GetString(bytes));
        Assert.Equal(new MeterCommandMessage(42), JsonSerializer.Deserialize<MeterCommandMessage>(bytes, MeterCommandQueue.JsonOptions));

        var properties = MeterCommandQueue.DeliveryProperties(42);
        Assert.Equal("42", properties.MessageId);
        Assert.Equal("application/json", properties.ContentType);
        Assert.True(properties.Persistent);
    }

    [Fact]
    public void Postgres_model_matches_existing_migration_snapshot()
    {
        using var db = PostgresWithoutNetwork(new QueueUpdateInterceptor());
        Assert.False(db.Database.HasPendingModelChanges());
    }

    private static MeterCommand TestCommand(int id, string status, DateTimeOffset createdAt) => new()
    {
        MeterCommandId = id, Status = status, CreatedAt = createdAt,
    };

    private static MdmsDbContext PostgresWithoutNetwork(QueueUpdateInterceptor interceptor) =>
        new(new DbContextOptionsBuilder<MdmsDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=unused;Username=unused;Pooling=false")
            .UseSnakeCaseNamingConvention()
            .AddInterceptors(interceptor)
            .Options);

    private sealed class ScriptedPublisher(params bool[] confirmations) : IMeterCommandPublisher
    {
        public List<int> Attempts { get; } = [];
        public Task<bool> TryPublishAsync(int commandId, CancellationToken ct)
        {
            Attempts.Add(commandId);
            return Task.FromResult(confirmations[Attempts.Count - 1]);
        }
    }

    // Exercises EF's PostgreSQL SQL generation and the orchestration without a live database.
    private sealed class QueueUpdateInterceptor : DbConnectionInterceptor, IDbCommandInterceptor
    {
        public bool FailFirstUpdate { get; init; }
        private bool _failed;
        public List<(int Id, string Sql)> Updates { get; } = [];

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());

        public ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            if (FailFirstUpdate && !_failed)
            {
                _failed = true;
                throw new Npgsql.NpgsqlException("Simulated status update failure.", new IOException("Disconnected."));
            }

            var parameters = command.Parameters.Cast<DbParameter>().ToArray();
            int id = Assert.Single(parameters.Select(p => p.Value).OfType<int>());
            var queued = Assert.Single(parameters, p => p.Value is string);
            Assert.Equal(CommandStatus.Queued, queued.Value);
            string sql = command.CommandText.Replace("@" + queued.ParameterName.TrimStart('@'), "'Queued'", StringComparison.Ordinal);
            Updates.Add((id, sql));
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(1));
        }
    }
}
