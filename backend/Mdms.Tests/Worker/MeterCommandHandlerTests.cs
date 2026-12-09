using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Worker.MeterCommands;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Tests.Worker;

public sealed class MeterCommandHandlerTests
{
    [Theory]
    [InlineData(MeterStatus.Active, 1, true)]
    [InlineData(MeterStatus.Active, null, true)]
    [InlineData(MeterStatus.Active, 2, false)]
    [InlineData(MeterStatus.Deactivated, 1, false)]
    [InlineData(MeterStatus.Pending, 1, false)]
    [InlineData(null, 1, false)]
    public async Task Ping_reachability_uses_current_meter_eligibility(string? meterStatus, int? zone, bool reachable)
    {
        await using var db = NewDatabase();
        if (meterStatus is not null)
        {
            db.Meters.Add(NewMeter(meterStatus));
            await db.SaveChangesAsync();
        }

        var outcome = await new MeterCommandHandlers(db).ExecuteAsync(Command(CommandType.Ping, zone), CancellationToken.None);

        Assert.Equal(reachable, outcome.Succeeded);
        Assert.StartsWith(reachable ? "Reachable (simulated)" : "Unreachable (simulated)", outcome.Result);
        Assert.Empty(db.MeterReadings);
        Assert.Equal(meterStatus, db.Meters.SingleOrDefault()?.Status);
    }

    [Fact]
    public async Task Latest_reading_uses_actual_newest_measurements_and_full_timestamp()
    {
        await using var db = NewDatabase();
        var time = new DateTimeOffset(2026, 12, 9, 9, 0, 0, TimeSpan.Zero).AddTicks(1_234_560);
        db.Meters.AddRange(NewMeter(MeterStatus.Active), new Meter
        {
            MeterId = 2, MeterNumber = "M-2", Status = MeterStatus.Active, ZoneId = 1,
            Address = "Test", TariffCategory = TariffCategory.Domestic,
        });
        db.MeterReadings.AddRange(
            new MeterReading { MeterId = 1, ReadAt = time, RegisterKwh = 123.456m, ConsumptionKwh = 2.125m },
            new MeterReading { MeterId = 1, ReadAt = time.AddMinutes(-1), RegisterKwh = 121.331m, ConsumptionKwh = 0.331m },
            new MeterReading { MeterId = 2, ReadAt = time.AddMinutes(1), RegisterKwh = 999m, ConsumptionKwh = 9m });
        await db.SaveChangesAsync();

        var outcome = await new MeterCommandHandlers(db).ExecuteAsync(Command(CommandType.LatestReading), CancellationToken.None);

        Assert.True(outcome.Succeeded);
        Assert.Equal("Reading at 2026-12-09T09:00:00.1234560+00:00. Register 123.456 kWh. Interval consumption 2.125 kWh.",
            outcome.Result);
        Assert.Equal(3, await db.MeterReadings.CountAsync());
    }

    [Fact]
    public async Task Latest_reading_with_no_data_fails_with_a_meaningful_result()
    {
        await using var db = NewDatabase();
        db.Meters.Add(NewMeter(MeterStatus.Active));
        await db.SaveChangesAsync();

        var result = await new MeterCommandHandlers(db).ExecuteAsync(Command(CommandType.LatestReading), CancellationToken.None);

        Assert.Equal(new CommandOutcome(false, "No readings are available for this meter."), result);
    }

    [Theory]
    [InlineData(MeterStatus.Active, 2)]
    [InlineData(MeterStatus.Deactivated, 1)]
    [InlineData(null, 1)]
    public async Task Latest_reading_never_reports_data_for_ineligible_meters(string? meterStatus, int zone)
    {
        await using var db = NewDatabase();
        if (meterStatus is not null) db.Meters.Add(NewMeter(meterStatus));
        db.MeterReadings.Add(new MeterReading { MeterId = 1, ReadAt = DateTimeOffset.UtcNow, RegisterKwh = 123m });
        await db.SaveChangesAsync();

        var result = await new MeterCommandHandlers(db).ExecuteAsync(Command(CommandType.LatestReading, zone), CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.DoesNotContain("123", result.Result);
    }

    [Fact]
    public async Task Unsupported_persisted_command_returns_a_safe_terminal_result()
    {
        await using var db = NewDatabase();
        var result = await new MeterCommandHandlers(db).ExecuteAsync(Command("Unsupported"), CancellationToken.None);
        Assert.Equal(new CommandOutcome(false, "Unsupported meter command."), result);
    }

    private static CommandSnapshot Command(string type, int? zone = 1) => new(CommandStatus.Pending, 0, 1, type, zone);

    private static MdmsDbContext NewDatabase() =>
        new(new DbContextOptionsBuilder<MdmsDbContext>().UseInMemoryDatabase(Guid.NewGuid().ToString()).Options);

    private static Meter NewMeter(string status) => new()
    {
        MeterId = 1, MeterNumber = "M-1", Status = status, ZoneId = 1,
        Address = "Test", TariffCategory = TariffCategory.Domestic,
    };
}
