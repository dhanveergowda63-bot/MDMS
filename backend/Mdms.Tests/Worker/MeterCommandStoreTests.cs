using System.Data.Common;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Worker.MeterCommands;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

namespace Mdms.Tests.Worker;

public sealed class MeterCommandStoreTests
{
    [Theory]
    [InlineData(CommandStatus.Pending, 0, true)]
    [InlineData(CommandStatus.Queued, -120, true)]
    [InlineData(CommandStatus.Processing, -120, true)]
    [InlineData(CommandStatus.Processing, -5, false)]
    [InlineData(CommandStatus.Processing, null, true)]
    [InlineData(CommandStatus.Succeeded, -120, false)]
    [InlineData(CommandStatus.Failed, -120, false)]
    public async Task Actual_claim_predicate_respects_the_lease_and_attempt_ownership(string status, int? startedOffsetSeconds, bool canClaim)
    {
        await using var db = new MdmsDbContext(new DbContextOptionsBuilder<MdmsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);
        db.MeterCommands.Add(new MeterCommand
        {
            MeterCommandId = 42,
            Status = status,
            Attempts = 1,
            StartedAt = startedOffsetSeconds is int offset ? DateTimeOffset.UtcNow.AddSeconds(offset) : null,
        });
        await db.SaveChangesAsync();
        var store = new MeterCommandStore(db);

        Assert.Equal(canClaim, await store.Claimable(42, 1).AnyAsync());
        Assert.False(await store.Claimable(42, 0).AnyAsync());
    }

    [Fact]
    public async Task Relational_claim_is_one_compare_and_swap_with_a_database_clock_lease_and_attempt_increment()
    {
        var sql = new UpdateInterceptor(1, 0);
        await using var first = MakeContext(sql);
        await using var competing = MakeContext(sql);

        Assert.True(await new MeterCommandStore(first).TryClaimAsync(42, 1, CancellationToken.None));
        // The other consumer observed the same attempt. An affected-row count of zero means it lost the claim.
        Assert.False(await new MeterCommandStore(competing).TryClaimAsync(42, 1, CancellationToken.None));

        Assert.Equal(2, sql.Updates.Count);
        foreach (var update in sql.Updates)
        {
            Assert.Matches(@"UPDATE meter_commands AS \w+", update.Sql);
            Assert.Contains($"SET status = {update.ParameterFor(CommandStatus.Processing)}", update.Sql);
            Assert.Matches(@"attempts = \w+\.attempts \+ 1", update.Sql);
            Assert.Contains("started_at = now()", update.Sql);
            Assert.Matches($@"meter_command_id = {update.ParameterFor(42)}", update.Sql);
            Assert.Matches($@"attempts = {update.ParameterFor(1)}", update.Sql);
            Assert.Contains("'Pending'", update.Sql);
            Assert.Contains("'Queued'", update.Sql);
            Assert.Contains("'Processing'", update.Sql);
            Assert.Contains("started_at IS NULL", update.Sql);
            Assert.Contains("started_at <= now()", update.Sql);
            Assert.Contains("60", update.Sql);
            Assert.Contains("attempts < 3", update.Sql);
        }
    }

    [Fact]
    public async Task Completion_and_retry_updates_cannot_overwrite_a_newer_attempt_or_terminal_state()
    {
        var sql = new UpdateInterceptor(0, 0, 1);
        await using var db = MakeContext(sql);
        var store = new MeterCommandStore(db);

        Assert.False(await store.TryCompleteAsync(42, 1, new(true, "Late result"), CancellationToken.None));
        Assert.False(await store.TryReleaseForRetryAsync(42, 1, CancellationToken.None));
        Assert.True(await store.TryCompleteAsync(42, 2, new(true, "Result"), CancellationToken.None));

        Assert.Equal(3, sql.Updates.Count);
        foreach (var update in sql.Updates)
        {
            string where = update.Sql[update.Sql.IndexOf("WHERE", StringComparison.Ordinal)..];
            Assert.Contains("status = 'Processing'", where);
            Assert.Contains($"meter_command_id = {update.ParameterFor(42)}", where);
            Assert.Contains($"attempts = {update.ParameterFor(update == sql.Updates[2] ? 2 : 1)}", where);
            Assert.DoesNotContain("attempts", update.Sql[..update.Sql.IndexOf("WHERE", StringComparison.Ordinal)]);
        }
        Assert.Contains("attempts < 3", sql.Updates[1].Sql);
        Assert.Contains("completed_at = now()", sql.Updates[2].Sql);
    }

    [Fact]
    public async Task Exhaustion_only_finalizes_an_eligible_row_at_the_attempt_limit()
    {
        var sql = new UpdateInterceptor(0, 1);
        await using var db = MakeContext(sql);
        var store = new MeterCommandStore(db);

        Assert.False(await store.TryFailExhaustedAsync(42, 3, CancellationToken.None));
        Assert.True(await store.TryFailExhaustedAsync(42, 3, CancellationToken.None));

        Assert.All(sql.Updates, update =>
        {
            Assert.Contains($"SET status = {update.ParameterFor(CommandStatus.Failed)}", update.Sql);
            Assert.Contains("completed_at = now()", update.Sql);
            Assert.Contains("started_at <= now()", update.Sql);
            Assert.Contains($"attempts = {update.ParameterFor(3)}", update.Sql);
            Assert.Contains("attempts >= 3", update.Sql);
            Assert.DoesNotContain("attempts +", update.Sql);
        });
    }

    private static MdmsDbContext MakeContext(UpdateInterceptor sql) =>
        new(new DbContextOptionsBuilder<MdmsDbContext>()
            .UseNpgsql("Host=127.0.0.1;Database=unused;Username=unused;Pooling=false")
            .UseSnakeCaseNamingConvention().AddInterceptors(sql).Options);

    private sealed record Update(string Sql, Dictionary<object, string> Parameters)
    {
        public string ParameterFor(object value) => Parameters[value];
    }

    // The provider generates the PostgreSQL statements. The test scripts affected-row counts and never opens a connection.
    private sealed class UpdateInterceptor(params int[] affectedRows) : DbConnectionInterceptor, IDbCommandInterceptor
    {
        public List<Update> Updates { get; } = [];

        public override ValueTask<InterceptionResult> ConnectionOpeningAsync(
            DbConnection connection, ConnectionEventData eventData, InterceptionResult result, CancellationToken cancellationToken = default) =>
            ValueTask.FromResult(InterceptionResult.Suppress());

        public ValueTask<InterceptionResult<int>> NonQueryExecutingAsync(
            DbCommand command, CommandEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            var parameters = command.Parameters.Cast<DbParameter>()
                .Where(p => p.Value is not null and not DBNull)
                .ToDictionary(p => p.Value!, p => "@" + p.ParameterName.TrimStart('@'));
            Updates.Add(new(command.CommandText, parameters));
            return ValueTask.FromResult(InterceptionResult<int>.SuppressWithResult(affectedRows[Updates.Count - 1]));
        }
    }
}
