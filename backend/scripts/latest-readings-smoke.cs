#:sdk Microsoft.NET.Sdk.Web
#:project ../Mdms.Api/Mdms.Api.csproj
#:property PublishAot=false

using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Mdms.Api.Features.Alerts;
using Mdms.Api.Features.Meters;
using Mdms.Api.Features.Readings;
using Mdms.Contracts.Readings;
using Mdms.Data;
using Mdms.Security;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;

const string simulatorKey = "latest-readings-fixture-only";
var fixture = new ReadingFixture();
var builder = WebApplication.CreateBuilder(new WebApplicationOptions { EnvironmentName = "Development" });
builder.WebHost.UseUrls("http://127.0.0.1:0");
builder.Logging.ClearProviders();
builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
{
    ["Security:RequireAuthentication"] = "true",
    ["Jwt:SigningKey"] = "latest-readings-fixture-signing-key-only-0123456789",
    ["Jwt:Issuer"] = "latest-readings-fixture",
    ["Jwt:Audience"] = "latest-readings-fixture",
    ["Jwt:AccessTokenMinutes"] = "60",
    ["Simulator:ApiKey"] = simulatorKey,
    ["Cors:AllowedOrigins:0"] = "http://127.0.0.1:5173",
});
builder.Services.AddMdmsSecurity(builder.Configuration);
builder.Services.AddScoped<IUserSessionCheck, SessionFixture>();
builder.Services.AddControllers().AddApplicationPart(typeof(ReadingsController).Assembly);
builder.Services.AddProblemDetails();
builder.Services.AddScoped<MeterQueries>();
builder.Services.AddScoped<ReadingQueries>();
builder.Services.AddScoped<ReadingCommands>();
builder.Services.AddScoped<SimulatorMeterQueries>();
builder.Services.AddSingleton<HighConsumptionWorkQueue>();
builder.Services.AddDbContext<MdmsDbContext>(options => options
    .UseNpgsql("Host=127.0.0.1;Port=1;Database=latest_readings_fixture;Username=fixture")
    .UseSnakeCaseNamingConvention().AddInterceptors(fixture));
await using var app = builder.Build();
app.UseExceptionHandler();
app.UseRouting();
app.UseMdmsSecurity();
app.MapControllers();
await app.StartAsync();
var address = app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.Single();
using var client = new HttpClient { BaseAddress = new(address), Timeout = TimeSpan.FromSeconds(10) };
var jwt = app.Services.GetRequiredService<IJwtTokenService>();
var enterprise = jwt.CreateAccessToken(501, Roles.Enterprise, null).Token;
var zone = jwt.CreateAccessToken(601, Roles.ZoneAdmin, 7).Token;
var invalidZone = jwt.CreateAccessToken(602, Roles.ZoneAdmin, 0).Token;
var owner = jwt.CreateAccessToken(701, Roles.Customer, 7).Token;
var otherOwner = jwt.CreateAccessToken(702, Roles.Customer, 7).Token;

const string latest = "/api/v1/meters/126/readings/latest";

static void Check(bool condition, string message)
{
    if (!condition) throw new InvalidOperationException(message);
}

async Task<HttpResponseMessage> Get(string path, string? token, bool simulator = false, CancellationToken ct = default)
{
    using var request = new HttpRequestMessage(HttpMethod.Get, path);
    if (token is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
    if (simulator) request.Headers.Add("X-Simulator-Api-Key", simulatorKey);
    return await client.SendAsync(request, ct);
}

async Task Expect(HttpResponseMessage response, HttpStatusCode expected, string label)
{
    using (response)
        Check(response.StatusCode == expected,
            $"{label}: {response.RequestMessage?.RequestUri} returned {response.StatusCode} {response.Headers.WwwAuthenticate} {await response.Content.ReadAsStringAsync()}");
}

async Task<LatestReadingsDto> Page(string path, string token)
{
    using var response = await Get(path, token);
    Check(response.StatusCode == HttpStatusCode.OK, $"{path}: {response.StatusCode} {await response.Content.ReadAsStringAsync()}\n{fixture.LastCommand}");
    Check(response.Headers.CacheControl?.NoStore == true, "Latest readings must be served without response caching.");
    return (await response.Content.ReadFromJsonAsync<LatestReadingsDto>())!;
}

static string Cursor(DateTimeOffset time) => Uri.EscapeDataString(time.ToString("yyyy-MM-dd'T'HH:mm:ss.ffffffzzz", CultureInfo.InvariantCulture));

try
{
    var initial = await Page(latest + "?limit=2", enterprise);
    Check(initial.MeterId == 126 && initial.Readings.Select(r => r.ReadingId).SequenceEqual(new long[] { 3_000_000_005, 3_000_000_006 })
        && initial.NextCursor == ReadingFixture.Start.AddTicks(60) && !initial.HasMore, "The initial batch is the newest two readings in chronological order.");
    Check(initial.Readings[0].RegisterKwh == 45.005m && initial.Readings[0].ConsumptionKwh == 0.125m, "Return stored register and interval values.");
    Check(initial.NextCursor?.Offset == TimeSpan.Zero && initial.ServerTime.Offset == TimeSpan.Zero, "Server time and returned cursor are UTC.");
    Check(fixture.LastLimit == 2 && fixture.LastCommand.Contains("read_at DESC") && fixture.LatestCommandCount == 1,
        "The initial request runs one bounded descending SQL query.");

    await Page(latest, zone);
    Check(fixture.LastLimit == 100 && fixture.LastCommand.Contains("m.zone_id"), "Zone scope and default limit are applied in SQL.");
    await Page(latest + "?limit=500", owner);
    Check(fixture.LastLimit == 500 && fixture.LastCommand.Contains("m.owner_id"), "Ownership scope and maximum limit are applied in SQL.");
    await Expect(await Get(latest, otherOwner), HttpStatusCode.NotFound, "Same-zone non-owner");
    await Expect(await Get("/api/v1/meters/128/readings/latest", zone), HttpStatusCode.NotFound, "Cross-zone meter");
    await Expect(await Get("/api/v1/meters/999/readings/latest", enterprise), HttpStatusCode.NotFound, "Unknown meter");
    var empty = await Page("/api/v1/meters/129/readings/latest", owner);
    Check(empty.Readings.Count == 0 && empty.NextCursor is null && !empty.HasMore, "An owned meter can have no readings.");

    var rawCursor = ReadingFixture.Start.AddTicks(10).ToOffset(TimeSpan.FromMinutes(330));
    var drained = new List<long>();
    var cursor = rawCursor;
    for (int pageIndex = 0; pageIndex < 3; pageIndex++)
    {
        var batch = await Page(latest + "?limit=2&cursor=" + Cursor(cursor), owner);
        Check(batch.Readings.Count == (pageIndex == 2 ? 1 : 2) && batch.HasMore == (pageIndex < 2),
            "The extra row signals pending readings, including a final short page.");
        drained.AddRange(batch.Readings.Select(r => r.ReadingId));
        Check(batch.NextCursor == batch.Readings[^1].ReadAt && fixture.LastCursor == cursor.ToUniversalTime() && fixture.LastLimit == 3,
            "The cursor preserves microseconds, uses a strict SQL boundary and advances to the last returned reading.");
        cursor = batch.NextCursor!.Value;
    }
    Check(drained.SequenceEqual(Enumerable.Range(2, 5).Select(i => 3_000_000_000L + i)), "Backlog pages have no gaps or duplicate readings.");
    var pending = await Page(latest + "?cursor=" + Cursor(cursor), owner);
    Check(pending.Readings.Count == 0 && pending.NextCursor == cursor && !pending.HasMore, "An empty poll keeps the same cursor.");
    var zulu = await Page(latest + "?limit=1&cursor=2026-12-08T05:30:00.000001Z", owner);
    Check(zulu.Readings.Single().ReadingId == 3_000_000_002L && zulu.HasMore, "A Z suffix preserves the next microsecond boundary.");
    var wholeSecond = await Page(latest + "?limit=1&cursor=2026-12-08T05:30:00Z", owner);
    Check(wholeSecond.Readings.Single().ReadingId == 3_000_000_001L, "Fractional seconds are optional.");
    Console.WriteLine("PASS latest snapshot, SQL bounds, UTC microseconds, lookahead pagination and empty results");

    int beforeRejected = fixture.LatestCommandCount;
    foreach (var query in new[] { "limit=0", "limit=501", "limit=x", "limit=", "cursor=", "cursor=%20", "cursor=invalid",
        "cursor=2026-12-08", "cursor=2026-12-08T05:30:00", "cursor=2026-12-08T05:30:00.Z",
        "cursor=2026-12-08T05:30:00.0000001Z", "cursor=2026-12-08T05:30:00%2B15%3A00" })
    {
        await Expect(await Get(latest + "?" + query, enterprise), HttpStatusCode.BadRequest, query);
    }
    await Expect(await Get(latest, null), HttpStatusCode.Unauthorized, "Anonymous request");
    await Expect(await Get(latest, null, simulator: true), HttpStatusCode.Unauthorized, "Simulator-only request");
    await Expect(await Get(latest, invalidZone), HttpStatusCode.Forbidden, "Invalid zone claim");
    Check(fixture.LatestCommandCount == beforeRejected, "Rejected requests never query readings.");
    Console.WriteLine("PASS request validation, role access, out-of-scope privacy and simulator exclusion");

    using var cancellation = new CancellationTokenSource();
    var blocked = Get("/api/v1/meters/130/readings/latest", enterprise, ct: cancellation.Token);
    await fixture.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
    await cancellation.CancelAsync();
    try { using var unused = await blocked; }
    catch (OperationCanceledException) when (cancellation.IsCancellationRequested) { }
    await fixture.Cancelled.Task.WaitAsync(TimeSpan.FromSeconds(5));
    Console.WriteLine("PASS client cancellation reaches the asynchronous database command");

    using var dailyResponse = await Get("/api/v1/meters/126/readings?from=2026-12-08&to=2026-12-08", owner);
    Check(dailyResponse.StatusCode == HttpStatusCode.OK, $"Daily range failed: {dailyResponse.StatusCode}\n{fixture.LastCommand}");
    using var hourlyResponse = await Get("/api/v1/meters/126/readings/hourly?date=2026-12-08", owner);
    Check(hourlyResponse.StatusCode == HttpStatusCode.OK, $"Hourly range failed: {hourlyResponse.StatusCode}\n{fixture.LastCommand}");
    var daily = await dailyResponse.Content.ReadFromJsonAsync<DailyReadingDto[]>();
    var hourly = await hourlyResponse.Content.ReadFromJsonAsync<HourlyReadingDto[]>();
    Check(daily?.Single().ConsumptionKwh == 0.750m && daily.Single().ReadingKwh == 45.006m &&
        hourly?.Length == 6 && hourly.All(r => r.Hour == 11) && hourly[^1].ReadingKwh == 45.006m,
        "The existing daily aggregation and per-reading hourly response remain compatible.");

    foreach (string query in new[] { "?from=2026-12-08&to=2026-12-08", "/hourly?date=2026-12-08", "/hourly?date=2026-12-08&aggregate=true" })
    {
        int beforeRanges = fixture.RangeCommandCount;
        await Expect(await Get("/api/v1/meters/126/readings" + query, otherOwner), HttpStatusCode.NotFound, "Range denied to non-owner");
        await Expect(await Get("/api/v1/meters/128/readings" + query, zone), HttpStatusCode.NotFound, "Range denied across zones");
        await Expect(await Get("/api/v1/meters/999/readings" + query, enterprise), HttpStatusCode.NotFound, "Unknown range meter");
        await Expect(await Get("/api/v1/meters/126/readings" + query, zone), HttpStatusCode.OK, "Zone range access");
        await Expect(await Get("/api/v1/meters/126/readings" + query, enterprise), HttpStatusCode.OK, "Enterprise range access");
        using var emptyRange = await Get("/api/v1/meters/129/readings" + query, owner);
        Check(emptyRange.StatusCode == HttpStatusCode.OK &&
            (await emptyRange.Content.ReadFromJsonAsync<System.Text.Json.JsonElement>()).GetArrayLength() == 0,
            "An owned meter with no matching readings returns an empty range.");
        Check(fixture.RangeCommandCount == beforeRanges + 6, "Each range request authorizes and reads using one SQL statement.");
    }
    Console.WriteLine("PASS daily and hourly ranges combine meter scope and readings in one SQL statement");

    // Simulate a chart query made after later readings have committed, using the page's earlier meter timestamp.
    string cutoff = Cursor(ReadingFixture.Start.AddTicks(30));
    using var chartDay = await Get("/api/v1/meters/126/readings/hourly?date=2026-12-08&through=" + cutoff, owner);
    using var chartPeriod = await Get("/api/v1/meters/126/readings?from=2026-12-08&to=2026-12-08&through=" + cutoff, owner);
    using var hourlyBuckets = await Get("/api/v1/meters/126/readings/hourly?date=2026-12-08&aggregate=true&through=" + cutoff, owner);
    var snapshotHours = await chartDay.Content.ReadFromJsonAsync<HourlyReadingDto[]>();
    var snapshotDays = await chartPeriod.Content.ReadFromJsonAsync<DailyReadingDto[]>();
    var snapshotBuckets = await hourlyBuckets.Content.ReadFromJsonAsync<HourlyReadingDto[]>();
    var afterSnapshot = await Page(latest + "?cursor=" + cutoff, owner);
    Check(snapshotHours?.Length == 3 && snapshotDays?.Single().ConsumptionKwh == 0.375m &&
        snapshotBuckets?.Single().Hour == 11 && snapshotBuckets.Single().ConsumptionKwh == 0.375m &&
        snapshotBuckets.Single().ReadingKwh == 45.003m && snapshotDays.Single().ReadingKwh == 45.003m &&
        afterSnapshot.Readings.Select(r => r.ReadingId).SequenceEqual(new long[] { 3_000_000_004, 3_000_000_005, 3_000_000_006 }),
        "The inclusive aggregate cutoff and exclusive live cursor cover the same microsecond boundary without overlap.");
    Console.WriteLine("PASS hourly and daily snapshot cutoff excludes later arrivals and hands them to the cursor");

    using var ingest = new HttpRequestMessage(HttpMethod.Post, "/api/v1/readings/ingest")
    {
        Content = JsonContent.Create(new { readings = new[] { new { meterId = 0, readAt = ReadingFixture.Start, registerKwh = 1 } } }),
    };
    ingest.Headers.Add("X-Simulator-Api-Key", simulatorKey);
    using var ingestResponse = await client.SendAsync(ingest);
    var ingestResult = await ingestResponse.Content.ReadFromJsonAsync<IngestReadingsResult>();
    Check(ingestResponse.StatusCode == HttpStatusCode.OK && ingestResult?.Rejected == 1,
        "The simulator still authenticates to D1 ingestion and invalid readings are rejected.");
    Console.WriteLine("PASS existing daily and hourly responses and the D1 simulator authentication and validation path");
}
finally
{
    await app.StopAsync();
}

sealed class SessionFixture : IUserSessionCheck
{
    public Task<bool> IsValidAsync(int userId, DateTimeOffset issuedAt, CancellationToken ct) => Task.FromResult(true);
}

sealed class ReadingFixture : DbCommandInterceptor, IDbConnectionInterceptor
{
    internal static readonly DateTimeOffset Start = new(2026, 12, 8, 5, 30, 0, TimeSpan.Zero);
    private static readonly LatestReadingDto[] Readings = Enumerable.Range(1, 6)
        .Select(i => new LatestReadingDto(3_000_000_000L + i, Start.AddTicks(i * 10), 45m + .001m * i, .125m)).ToArray();
    private static readonly LatestReadingDto[] RangeReadings =
    [
        new(2_999_999_999L, new(2026, 12, 7, 18, 29, 59, TimeSpan.Zero), 44m, 30m),
        ..Readings,
        new(3_000_000_007L, new(2026, 12, 8, 18, 30, 0, TimeSpan.Zero), 75m, 30m),
    ];
    public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public TaskCompletionSource Cancelled { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
    public string LastCommand { get; private set; } = "";
    public int LastLimit { get; private set; }
    public DateTimeOffset? LastCursor { get; private set; }
    public int LatestCommandCount { get; private set; }
    public int RangeCommandCount { get; private set; }

    public ValueTask<InterceptionResult> ConnectionOpeningAsync(DbConnection connection, ConnectionEventData eventData,
        InterceptionResult result, CancellationToken ct = default) => ValueTask.FromResult(InterceptionResult.Suppress());

    public override async ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData data,
        InterceptionResult<DbDataReader> result, CancellationToken ct = default)
    {
        LastCommand = command.CommandText;
        int meter = (int)Parameter(command, @"\bm\.meter_id\s*=")!;
        int owner = meter is 127 or 128 ? 702 : 701;
        int zone = meter == 128 ? 9 : 7;
        bool visible = meter is >= 126 and <= 130 &&
            (Parameter(command, @"\bm\.zone_id\s*=") is not int z || z == zone) &&
            (Parameter(command, @"\bm\.owner_id\s*=") is not int u || u == owner);

        var table = new DataTable();
        if (Parameter(command, @"\bLIMIT") is int limit)
        {
            LatestCommandCount++;
            LastLimit = limit;
            LastCursor = (DateTimeOffset?)Parameter(command, @"\bm0\.read_at\s*>");
            if (!LastCommand.Contains("m0.meter_id = @") || LastCommand.Contains("OFFSET") || LastCommand.Contains("source"))
                throw new InvalidOperationException("Expected a bounded, projected keyset query.");

            if (meter == 130)
            {
                Started.TrySetResult();
                try { await Task.Delay(Timeout.Infinite, ct); }
                catch (OperationCanceledException) when (ct.IsCancellationRequested)
                {
                    Cancelled.TrySetResult();
                    throw;
                }
            }

            table.Columns.Add("missing", typeof(bool));
            table.Columns.Add("reading_id", typeof(long));
            AddReadingColumns(table);
            if (visible)
            {
                var selected = meter == 129 ? [] : LastCursor is { } cursor
                    ? Readings.Where(r => r.ReadAt > cursor).Take(LastLimit).ToArray()
                    : Readings.Reverse().Take(LastLimit).ToArray();
                if (selected.Length == 0) table.Rows.Add(true, DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);
                foreach (var r in selected) table.Rows.Add(false, r.ReadingId, r.ReadAt, r.RegisterKwh, r.ConsumptionKwh);
            }
        }
        else
        {
            RangeCommandCount++;
            if (!LastCommand.Contains("LEFT JOIN") || !LastCommand.Contains("FROM meters AS m") ||
                Parameter(command, @"\b\w+\.read_at\s*>=") is not DateTimeOffset start ||
                Parameter(command, @"\b\w+\.read_at\s*<") is not DateTimeOffset end)
            {
                throw new InvalidOperationException($"Expected a bounded reading query anchored on the scoped meter.\n{LastCommand}");
            }

            var through = (DateTimeOffset?)Parameter(command, @"\b\w+\.read_at\s*<=");
            var selected = meter == 129 ? [] : RangeReadings.Where(r => r.ReadAt >= start && r.ReadAt < end &&
                (through is null || r.ReadAt <= through)).ToArray();
            if (LastCommand.Contains("GROUP BY"))
            {
                if (!LastCommand.Contains("sum(", StringComparison.OrdinalIgnoreCase) ||
                    !LastCommand.Contains("max(", StringComparison.OrdinalIgnoreCase) ||
                    !LastCommand.Contains("INNER JOIN meter_readings") ||
                    !LastCommand.Contains("AT TIME ZONE 'UTC'") ||
                    !command.Parameters.Cast<DbParameter>().Any(parameter => parameter.Value is double offset && offset == 330))
                {
                    throw new InvalidOperationException($"Expected SQL consumption aggregation with an IST bucket and last-register lookup.\n{LastCommand}");
                }
                table.Columns.Add("date", typeof(DateOnly));
                table.Columns.Add("hour", typeof(int));
                table.Columns.Add("register_kwh", typeof(decimal));
                table.Columns.Add("consumption_kwh", typeof(decimal));
                if (visible)
                {
                    bool hourly = LastCommand.Contains("date_part('hour'");
                    var groups = selected.GroupBy(r =>
                    {
                        var local = r.ReadAt.ToOffset(TimeSpan.FromMinutes(330));
                        return (Date: DateOnly.FromDateTime(local.DateTime), Hour: hourly ? local.Hour : 0);
                    });
                    foreach (var group in groups)
                        table.Rows.Add(group.Key.Date, group.Key.Hour, group.Last().RegisterKwh, group.Sum(r => r.ConsumptionKwh));
                    if (selected.Length == 0) table.Rows.Add(DBNull.Value, DBNull.Value, DBNull.Value, DBNull.Value);
                }
            }
            else
            {
                AddReadingColumns(table);
                if (visible)
                {
                    foreach (var r in selected) table.Rows.Add(r.ReadAt, r.RegisterKwh, r.ConsumptionKwh);
                    if (selected.Length == 0) table.Rows.Add(DBNull.Value, DBNull.Value, DBNull.Value);
                }
            }
        }
        return InterceptionResult<DbDataReader>.SuppressWithResult(table.CreateDataReader());
    }

    private static void AddReadingColumns(DataTable table)
    {
        table.Columns.Add("read_at", typeof(DateTimeOffset));
        table.Columns.Add("register_kwh", typeof(decimal));
        table.Columns.Add("consumption_kwh", typeof(decimal));
    }

    private static object? Parameter(DbCommand command, string prefix)
    {
        var match = Regex.Match(command.CommandText, prefix + @"\s*@(\w+)");
        return match.Success ? command.Parameters[match.Groups[1].Value].Value : null;
    }
}
