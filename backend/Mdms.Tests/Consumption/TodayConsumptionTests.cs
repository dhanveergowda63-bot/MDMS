using Mdms.Api.Features.Consumption;
using Mdms.Api.Features.Meters;
using Mdms.Api.Features.Zones;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Mdms.Tests.Payments;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Tests.Consumption;

// Today's cumulative consumption: India day boundaries, five-minute windows, ConsumptionKwh only,
// and the scope from the token (customer = own meters, zone admin = own zone).
public class TodayConsumptionTests
{
    // 2026-12-10 11:17 IST. The India day runs from 2026-12-09 18:30 UTC to 2026-12-10 18:30 UTC.
    private static readonly DateTimeOffset Now = new(2026, 12, 10, 5, 47, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset DayStartUtc = new(2026, 12, 9, 18, 30, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    private static readonly TestUser Enterprise = new(Roles.Enterprise, 1, null);
    private static readonly TestUser ZoneOneAdmin = new(Roles.ZoneAdmin, 2, 1);
    private static readonly TestUser CustomerTen = new(Roles.Customer, 10, 1);

    [Fact]
    public async Task Meter_sums_interval_consumption_into_cumulative_five_minute_windows()
    {
        using var db = Seeded();
        var today = await Queries(db, Enterprise).GetMeterAsync(100, default);

        Assert.NotNull(today);
        Assert.Equal(new DateOnly(2026, 12, 10), today.Date);
        Assert.Equal("Asia/Kolkata", today.TimeZone);
        Assert.Equal(5, today.BucketMinutes);
        // 0.020 + 0.015 (00:00 window) + 0.025 (00:05 window); the lifetime registers (1000.x) are never added.
        Assert.Equal(0.060m, today.TotalConsumptionKwh);
        Assert.Equal(3, today.ReadingCount);
        Assert.Equal(1, today.ReportingMeterCount);
        Assert.Equal(DayStartUtc.AddMinutes(5), today.LastReadingAt);
        Assert.Collection(today.Points,
            p =>
            {
                Assert.Equal(new DateTimeOffset(2026, 12, 10, 0, 0, 0, Ist), p.Time);
                Assert.Equal(Ist, p.Time.Offset);
                Assert.Equal(0.035m, p.ConsumptionKwh);
                Assert.Equal(0.035m, p.CumulativeConsumptionKwh);
                Assert.Equal(2, p.ReadingCount);
            },
            p =>
            {
                Assert.Equal(new DateTimeOffset(2026, 12, 10, 0, 5, 0, Ist), p.Time);
                Assert.Equal(0.025m, p.ConsumptionKwh);
                Assert.Equal(0.060m, p.CumulativeConsumptionKwh);
            });
    }

    [Fact]
    public async Task Ist_midnight_is_inclusive_and_next_midnight_exclusive()
    {
        using var db = Seeded();
        // Meter 100 also has 5 kWh one second before India midnight; meter 200 has 9 kWh at the next midnight.
        var meter100 = await Queries(db, Enterprise).GetMeterAsync(100, default);
        var meter200 = await Queries(db, Enterprise).GetMeterAsync(200, default);

        Assert.Equal(0.060m, meter100!.TotalConsumptionKwh);
        Assert.Equal(3.500m, meter200!.TotalConsumptionKwh);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 0, 0, 0, Ist), meter100.Points[0].Time);
    }

    [Fact]
    public async Task The_day_is_the_india_day_even_while_utc_is_still_yesterday()
    {
        using var db = Seeded();
        // 2026-12-09 19:00 UTC is 2026-12-10 00:30 IST.
        var clock = new FixedClock(new DateTimeOffset(2026, 12, 9, 19, 0, 0, TimeSpan.Zero));
        var today = await Queries(db, Enterprise, clock).GetMeterAsync(100, default);

        Assert.Equal(new DateOnly(2026, 12, 10), today!.Date);
        Assert.Equal(0.060m, today.TotalConsumptionKwh);
    }

    [Fact]
    public async Task Customer_gets_only_their_own_meters()
    {
        using var db = Seeded();
        var queries = Queries(db, CustomerTen);

        var mine = await queries.GetForCallerAsync(default);
        Assert.Equal(1.060m, mine.TotalConsumptionKwh);   // meters 100 and 101
        Assert.Equal(2, mine.ReportingMeterCount);
        Assert.Equal(mine.TotalConsumptionKwh, mine.Points[^1].CumulativeConsumptionKwh);

        Assert.NotNull(await queries.GetMeterAsync(101, default));
        Assert.Null(await queries.GetMeterAsync(102, default));   // another customer in the same zone
        Assert.Null(await queries.GetMeterAsync(200, default));   // another zone
        Assert.Null(await queries.GetMeterAsync(999, default));   // does not exist
    }

    [Fact]
    public async Task Zone_admin_gets_their_zone_and_a_measured_zero_is_a_real_point()
    {
        using var db = Seeded();
        var queries = Queries(db, ZoneOneAdmin);

        var zone = await queries.GetForCallerAsync(default);
        Assert.Equal(1.060m, zone.TotalConsumptionKwh);
        Assert.Equal(3, zone.ReportingMeterCount);   // meter 102 reported 0 kWh: it still reported

        // 11:10 window: one reading of 0 kWh. The windows between 00:05 and 11:10 had no readings and are absent.
        var zero = Assert.Single(zone.Points, p => p.Time == new DateTimeOffset(2026, 12, 10, 11, 10, 0, Ist));
        Assert.Equal(0m, zero.ConsumptionKwh);
        Assert.Equal(1, zero.ReadingCount);
        Assert.Equal(3, zone.Points.Count);

        Assert.Equal(1.060m, (await queries.GetZoneAsync(1, default))!.TotalConsumptionKwh);
        Assert.Null(await queries.GetZoneAsync(2, default));
        Assert.Null(await queries.GetMeterAsync(200, default));
    }

    [Fact]
    public async Task Zone_endpoint_refuses_another_zone_for_a_zone_admin()
    {
        using var db = Seeded();
        var controller = new TodayConsumptionController(Queries(db, ZoneOneAdmin), ZoneOneAdmin);

        var other = await controller.GetZone(2, default);
        var own = await controller.GetZone(1, default);

        Assert.IsType<NotFoundResult>(other.Result);
        Assert.Equal(1.060m, own.Value!.TotalConsumptionKwh);
    }

    [Fact]
    public async Task Enterprise_total_equals_the_sum_of_every_zone()
    {
        using var db = Seeded();
        var byZone = await Queries(db, Enterprise).GetByZoneAsync(default);

        // Every zone from the database, by name, also the one without readings.
        Assert.Equal(["Empty Zone", "Mangalore", "Udupi"], byZone.Zones.Select(z => z.ZoneName));
        var empty = byZone.Zones[0].Consumption;
        Assert.Empty(empty.Points);
        Assert.Equal(0m, empty.TotalConsumptionKwh);
        Assert.Null(empty.LastReadingAt);

        Assert.Equal(4.560m, byZone.Enterprise.TotalConsumptionKwh);
        Assert.Equal(byZone.Zones.Sum(z => z.Consumption.TotalConsumptionKwh), byZone.Enterprise.TotalConsumptionKwh);
        Assert.Equal(byZone.Zones.Sum(z => z.Consumption.ReportingMeterCount), byZone.Enterprise.ReportingMeterCount);
        Assert.Equal(byZone.Enterprise.TotalConsumptionKwh, byZone.Enterprise.Points[^1].CumulativeConsumptionKwh);
        foreach (var zone in byZone.Zones.Where(z => z.Consumption.Points.Count > 0))
            Assert.Equal(zone.Consumption.TotalConsumptionKwh, zone.Consumption.Points[^1].CumulativeConsumptionKwh);

        var mine = await Queries(db, Enterprise).GetForCallerAsync(default);
        Assert.Equal(byZone.Enterprise.TotalConsumptionKwh, mine.TotalConsumptionKwh);
    }

    [Fact]
    public async Task New_readings_update_the_current_window_then_a_new_window_is_added()
    {
        using var db = Seeded();
        var clock = new FixedClock(Now);
        var queries = Queries(db, Enterprise, clock);

        var before = (await queries.GetMeterAsync(200, default))!;
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 11, 15, 0, Ist), before.Points[^1].Time);

        // Still 11:15-11:20: the same last point grows.
        AddReading(db, 200, Now.AddSeconds(-20), 2000.5m, 0.25m);
        var sameWindow = (await queries.GetMeterAsync(200, default))!;
        Assert.Equal(before.Points.Count, sameWindow.Points.Count);
        Assert.Equal(3.750m, sameWindow.Points[^1].CumulativeConsumptionKwh);

        // 11:21: the next window starts.
        clock.Now = Now.AddMinutes(4);
        AddReading(db, 200, Now.AddMinutes(4), 2000.6m, 0.1m);
        var nextWindow = (await queries.GetMeterAsync(200, default))!;
        Assert.Equal(before.Points.Count + 1, nextWindow.Points.Count);
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 11, 20, 0, Ist), nextWindow.Points[^1].Time);
        Assert.Equal(3.850m, nextWindow.TotalConsumptionKwh);
        Assert.Equal(nextWindow.TotalConsumptionKwh, nextWindow.Points[^1].CumulativeConsumptionKwh);
    }

    [Fact]
    public async Task No_readings_today_gives_an_empty_series_not_zeros()
    {
        using var db = TestDb.Create();
        db.Zones.Add(Zone(1, "Mangalore"));
        db.SaveChanges();

        var today = await Queries(db, Enterprise).GetForCallerAsync(default);

        Assert.Empty(today.Points);
        Assert.Equal(0m, today.TotalConsumptionKwh);
        Assert.Equal(0, today.ReportingMeterCount);
        Assert.Null(today.LastReadingAt);
    }

    // ---------- data ----------

    private static TodayConsumptionQueries Queries(MdmsDbContext db, ICurrentUser user, TimeProvider? clock = null) =>
        new(db, new MeterQueries(db, user), new ZoneQueries(db, user), clock ?? new FixedClock(Now));

    private static MdmsDbContext Seeded()
    {
        var db = TestDb.Create();
        db.Zones.AddRange(Zone(1, "Mangalore"), Zone(2, "Udupi"), Zone(3, "Empty Zone"));
        db.Users.AddRange(Customer(10, 1), Customer(11, 1), Customer(20, 2));
        db.Meters.AddRange(Meter(100, 10, 1), Meter(101, 10, 1), Meter(102, 11, 1), Meter(200, 20, 2));

        AddReading(db, 100, DayStartUtc.AddSeconds(-1), 999.000m, 5m);                       // yesterday (IST)
        AddReading(db, 100, DayStartUtc, 1000.020m, 0.020m);                                  // 00:00:00 IST
        AddReading(db, 100, DayStartUtc.AddMinutes(4).AddSeconds(59), 1000.035m, 0.015m);     // 00:04:59
        AddReading(db, 100, DayStartUtc.AddMinutes(5), 1000.060m, 0.025m);                    // 00:05:00
        AddReading(db, 101, DayStartUtc.AddMinutes(6), 5001.000m, 1.000m);                    // 00:06
        AddReading(db, 102, new DateTimeOffset(2026, 12, 10, 5, 40, 0, TimeSpan.Zero), 300m, 0m);  // 11:10, measured 0
        AddReading(db, 200, new DateTimeOffset(2026, 12, 10, 5, 46, 10, TimeSpan.Zero), 2000.25m, 3.5m); // 11:16:10
        AddReading(db, 200, DayStartUtc.AddDays(1), 2009m, 9m);                               // tomorrow (IST)
        db.SaveChanges();
        return db;
    }

    private static void AddReading(MdmsDbContext db, int meterId, DateTimeOffset at, decimal register, decimal consumption)
    {
        db.MeterReadings.Add(new MeterReading
        {
            MeterId = meterId, ReadAt = at, RegisterKwh = register, ConsumptionKwh = consumption,
        });
        db.SaveChanges();
    }

    private static Zone Zone(int id, string name) =>
        new() { ZoneId = id, Name = name, Location = name, Pincode = "575001" };

    private static User Customer(int id, int zoneId) => new()
    {
        UserId = id, Name = $"Customer {id}", Email = $"customer{id}@example.com", Role = Roles.Customer,
        ZoneId = zoneId, PasswordHash = [], Salt = [],
    };

    private static Meter Meter(int id, int ownerId, int zoneId) => new()
    {
        MeterId = id, MeterNumber = $"M-{id}", OwnerId = ownerId, ZoneId = zoneId,
        Address = "Test address", TariffCategory = "Domestic", Status = MeterStatus.Active,
    };

    private sealed class TestUser(string role, int userId, int? zoneId) : ICurrentUser
    {
        public bool IsAuthenticated => true;
        public int UserId => userId;
        public string Role => role;
        public int? ZoneId => zoneId;
        public bool IsInRole(string value) => value == role;
        public int RequireZoneId() => zoneId ?? throw new InvalidOperationException("No zone.");
    }

    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = now;
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
