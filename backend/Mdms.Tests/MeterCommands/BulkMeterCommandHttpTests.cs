using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Auth;
using Mdms.Api.Features.MeterCommands;
using Mdms.Api.Features.Meters;
using Mdms.Contracts.MeterCommands;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.MeterCommands;
using Mdms.Security;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mdms.Tests.MeterCommands;

public sealed class BulkMeterCommandHttpTests : IAsyncLifetime
{
    private const string Endpoint = "/api/v1/meter-commands";
    private const string SimulatorKey = "meter-command-test-simulator";
    private readonly RecordingPublisher _publisher = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder([]);
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["Security:RequireAuthentication"] = "true";
        builder.Configuration["Jwt:Issuer"] = "test-issuer";
        builder.Configuration["Jwt:Audience"] = "test-audience";
        builder.Configuration["Jwt:SigningKey"] = Convert.ToHexString(System.Security.Cryptography.RandomNumberGenerator.GetBytes(32));
        builder.Configuration["Cors:AllowedOrigins:0"] = "http://localhost:5184";
        builder.Configuration["Simulator:ApiKey"] = SimulatorKey;

        builder.Services.AddControllers().AddApplicationPart(typeof(MeterCommandsController).Assembly);
        string database = Guid.NewGuid().ToString();
        builder.Services.AddDbContext<MdmsDbContext>(o => o.UseInMemoryDatabase(database));
        builder.Services.AddMdmsSecurity(builder.Configuration);
        builder.Services.AddScoped<IUserSessionCheck, UserSessionCheck>();
        builder.Services.AddScoped<MeterQueries>();
        builder.Services.AddScoped<AuditWriter>();
        builder.Services.AddScoped<BulkMeterCommandCommands>();
        builder.Services.AddScoped<BulkMeterCommandQueries>();
        builder.Services.AddScoped<MeterCommandDispatch>();
        builder.Services.AddSingleton<IMeterCommandPublisher>(_publisher);

        _app = builder.Build();
        _publisher.Services = _app.Services;
        _app.UseRouting();
        _app.UseMdmsSecurity();
        _app.MapControllers();
        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
            db.Zones.AddRange(
                new Zone { ZoneId = 1, Name = "North", Location = "North", Pincode = "123456" },
                new Zone { ZoneId = 2, Name = "South", Location = "South", Pincode = "234567" });
            db.Users.AddRange(
                TestUser(1, Roles.Enterprise, null),
                TestUser(2, Roles.ZoneAdmin, 1),
                TestUser(3, Roles.Customer, 1),
                TestUser(4, Roles.ZoneAdmin, 2),
                TestUser(5, Roles.Customer, 2));
            db.Meters.AddRange(
                TestMeter(11, 3, 1), TestMeter(12, 3, 1), TestMeter(13, 5, 2),
                TestMeter(14, 3, 1, MeterStatus.Pending), TestMeter(15, 3, 1, MeterStatus.Deactivated),
                TestMeter(16, 3, 1), TestMeter(17, 3, 1), TestMeter(18, 3, 1));
            await db.SaveChangesAsync();
        }
        await _app.StartAsync();
        var addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>();
        _client = new HttpClient { BaseAddress = new Uri(addresses!.Addresses.Single()) };
    }

    [Theory]
    [InlineData(1, Roles.Enterprise, null, CommandType.Ping, 13)]
    [InlineData(2, Roles.ZoneAdmin, 1, CommandType.LatestReading, 12)]
    public async Task Valid_post_returns_created_and_persists_the_complete_pending_request(
        int actor, string role, int? zoneId, string commandType, int secondMeter)
    {
        Authenticate(actor, role, zoneId);
        // A client cannot impersonate a different requester or change its zone in the body.
        using var response = await _client.PostAsJsonAsync(Endpoint + "/bulk",
            new { commandType, meterIds = new[] { 11, secondMeter, 11 }, requestedBy = 4, zoneId = 2 });
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var summary = Assert.IsType<BulkCommandSummaryDto>(await response.Content.ReadFromJsonAsync<BulkCommandSummaryDto>());
        Assert.Equal(Endpoint + "/" + summary.Id, response.Headers.Location!.AbsolutePath);
        Assert.Equal(commandType, summary.CommandType);
        Assert.Equal($"User {actor}", summary.RequestedBy);
        Assert.Equal(zoneId is null ? null : "North", summary.ZoneName);
        Assert.Equal(2, summary.Total);
        Assert.Equal(2, summary.Waiting);
        Assert.Equal("Running", summary.Status);

        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
        var bulk = await db.BulkCommandRequests.Include(b => b.Commands).SingleAsync();
        Assert.Equal(summary.Id, bulk.BulkCommandRequestId);
        Assert.Equal(actor, bulk.RequestedBy);
        Assert.Equal(zoneId, bulk.ZoneId);
        Assert.Equal(commandType, bulk.CommandType);
        Assert.Equal(TimeSpan.Zero, bulk.CreatedAt.Offset);
        Assert.Equal(bulk.CreatedAt, summary.CreatedAt);
        Assert.Equal(new[] { 11, secondMeter }, bulk.Commands.Select(c => c.MeterId).Order().ToArray());
        Assert.All(bulk.Commands, c =>
        {
            Assert.Equal(bulk.BulkCommandRequestId, c.BulkCommandRequestId);
            Assert.Equal(CommandStatus.Pending, c.Status);
            Assert.Equal(0, c.Attempts);
            Assert.Equal(bulk.CreatedAt, c.CreatedAt);
            Assert.Null(c.StartedAt);
            Assert.Null(c.CompletedAt);
            Assert.Null(c.Result);
        });
        Assert.False(_publisher.PublishedBeforeCommit);
        int attempted = Assert.Single(_publisher.Attempted);
        Assert.Contains(bulk.Commands, c => c.MeterCommandId == attempted);
        Assert.Equal(actor, (await db.AuditLogs.SingleAsync()).UserId);
    }

    [Theory]
    [InlineData("{\"commandType\":\"Restart\",\"meterIds\":[11]}")]
    [InlineData("{\"commandType\":\"ping\",\"meterIds\":[11]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":null}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[11,0]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[11,-9]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[11,999]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[13]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[11,13]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[11,14]}")]
    [InlineData("{\"commandType\":\"Ping\",\"meterIds\":[15]}")]
    [InlineData("null")]
    [InlineData("{")]
    public async Task Invalid_post_has_no_persistence_or_publish_side_effects(string json) =>
        await VerifyInvalidPostAsync(json);

    [Fact]
    public async Task More_than_100_ids_is_invalid_even_when_repeated() =>
        await VerifyInvalidPostAsync(JsonSerializer.Serialize(new
        {
            commandType = CommandType.Ping,
            meterIds = Enumerable.Repeat(11, 101),
        }));

    private async Task VerifyInvalidPostAsync(string json)
    {
        Authenticate(2, Roles.ZoneAdmin, 1);
        using var body = new StringContent(json, Encoding.UTF8, "application/json");
        using var response = await _client.PostAsync(Endpoint + "/bulk", body);
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        using var problem = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.Equal(400, problem.RootElement.GetProperty("status").GetInt32());
        Assert.Equal(JsonValueKind.Object, problem.RootElement.GetProperty("errors").ValueKind);
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
        Assert.False(await db.BulkCommandRequests.AnyAsync());
        Assert.False(await db.MeterCommands.AnyAsync());
        Assert.False(await db.AuditLogs.AnyAsync());
        Assert.Empty(_publisher.Attempted);
    }

    [Theory]
    [InlineData(false, false, HttpStatusCode.Unauthorized)]
    [InlineData(false, true, HttpStatusCode.Unauthorized)]
    [InlineData(true, false, HttpStatusCode.Forbidden)]
    public async Task All_routes_reject_callers_without_an_admin_JWT(bool customer, bool simulator, HttpStatusCode expected)
    {
        if (customer) Authenticate(3, Roles.Customer, 1);
        if (simulator) _client.DefaultRequestHeaders.Add("X-Simulator-Api-Key", SimulatorKey);

        using var response = await _client.PostAsJsonAsync(Endpoint + "/bulk",
            new CreateBulkCommandRequest { CommandType = CommandType.Ping, MeterIds = [11] });
        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(expected, (await _client.GetAsync(Endpoint + "/1")).StatusCode);
        Assert.Equal(expected, (await _client.GetAsync(Endpoint + "/1/commands")).StatusCode);
        Assert.Empty(_publisher.Attempted);
    }

    [Fact]
    public async Task Get_projects_all_counts_and_returns_the_MVC_result_array()
    {
        int id = await SeedBulkAsync(2, 1,
            (11, CommandStatus.Pending), (12, CommandStatus.Queued), (16, CommandStatus.Processing),
            (17, CommandStatus.Succeeded), (18, CommandStatus.Failed));
        Authenticate(2, Roles.ZoneAdmin, 1);
        var summary = await _client.GetFromJsonAsync<BulkCommandSummaryDto>($"{Endpoint}/{id}");
        Assert.Equal((5, 3, 1, 1, "Running"),
            (summary!.Total, summary.Waiting, summary.Succeeded, summary.Failed, summary.Status));
        Assert.Equal("North", summary.ZoneName);

        var json = await _client.GetStringAsync($"{Endpoint}/{id}/commands");
        using var document = JsonDocument.Parse(json);
        Assert.Equal(JsonValueKind.Array, document.RootElement.ValueKind);
        var rows = JsonSerializer.Deserialize<MeterCommandDto[]>(json, JsonSerializerOptions.Web)!;
        Assert.Equal(rows.Select(r => r.Id).Order(), rows.Select(r => r.Id));
        Assert.Equal(CommandStatus.All, rows.Select(r => r.Status).ToArray());
        Assert.Equal("M-17", rows[3].MeterNumber);
        Assert.Equal("Pong", rows[3].Result);
        Assert.Equal(1, rows[3].Attempts);
        Assert.NotNull(rows[3].CompletedAt);
        Assert.Equal(0, rows[0].Attempts);
        Assert.Null(rows[0].CompletedAt);
        Assert.Equal(new[] { "attempts", "completedAt", "id", "meterId", "meterNumber", "result", "status" },
            document.RootElement[0].EnumerateObject().Select(p => p.Name).Order(StringComparer.Ordinal).ToArray());
    }

    [Fact]
    public async Task Foreign_and_reassigned_requests_return_404_without_leaking_counts_or_rows()
    {
        int own = await SeedBulkAsync(2, 1, (11, CommandStatus.Succeeded), (12, CommandStatus.Pending));
        int foreign = await SeedBulkAsync(4, 2, (13, CommandStatus.Pending));
        int enterprise = await SeedBulkAsync(1, null, (12, CommandStatus.Pending));
        Authenticate(2, Roles.ZoneAdmin, 1);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync($"{Endpoint}/{own}")).StatusCode);

        await using (var scope = _app.Services.CreateAsyncScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
            var meter = await db.Meters.SingleAsync(m => m.MeterId == 11);
            meter.ZoneId = 2;
            meter.OwnerId = 5;
            await db.SaveChangesAsync();
        }

        foreach (int unavailable in new[] { own, foreign, enterprise, int.MaxValue })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Endpoint}/{unavailable}")).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await _client.GetAsync($"{Endpoint}/{unavailable}/commands")).StatusCode);
        }

        Authenticate(1, Roles.Enterprise, null);
        Assert.Equal(2, (await _client.GetFromJsonAsync<BulkCommandSummaryDto>($"{Endpoint}/{own}"))!.Total);
        Assert.Equal(2, (await _client.GetFromJsonAsync<MeterCommandDto[]>($"{Endpoint}/{own}/commands"))!.Length);
    }

    [Fact]
    public async Task Authorized_request_without_commands_returns_an_empty_array_and_completed_summary()
    {
        int id = await SeedBulkAsync(2, 1);
        Authenticate(2, Roles.ZoneAdmin, 1);
        Assert.Equal("[]", await _client.GetStringAsync($"{Endpoint}/{id}/commands"));
        var summary = await _client.GetFromJsonAsync<BulkCommandSummaryDto>($"{Endpoint}/{id}");
        Assert.Equal((0, 0, 0, 0, "Completed"),
            (summary!.Total, summary.Waiting, summary.Succeeded, summary.Failed, summary.Status));
    }

    private void Authenticate(int userId, string role, int? zoneId)
    {
        var token = _app.Services.GetRequiredService<IJwtTokenService>().CreateAccessToken(userId, role, zoneId);
        _client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token.Token);
    }

    private async Task<int> SeedBulkAsync(int actor, int? zone, params (int MeterId, string Status)[] commands)
    {
        await using var scope = _app.Services.CreateAsyncScope();
        var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
        var now = DateTimeOffset.UtcNow;
        var request = new BulkCommandRequest
        {
            RequestedBy = actor,
            ZoneId = zone,
            CommandType = CommandType.Ping,
            CreatedAt = now,
            Commands = commands.Select(c => new MeterCommand
            {
                MeterId = c.MeterId,
                Status = c.Status,
                CreatedAt = now,
                Result = c.Status == CommandStatus.Succeeded ? "Pong" : null,
                Attempts = c.Status == CommandStatus.Succeeded ? 1 : 0,
                CompletedAt = c.Status == CommandStatus.Succeeded ? now : null,
            }).ToList(),
        };
        db.BulkCommandRequests.Add(request);
        await db.SaveChangesAsync();
        return request.BulkCommandRequestId;
    }

    private static User TestUser(int id, string role, int? zoneId) => new()
    {
        UserId = id, Name = $"User {id}", Email = $"user{id}@example.com",
        Role = role, ZoneId = zoneId, PasswordHash = [], Salt = [],
        PasswordChangedAt = DateTimeOffset.UtcNow.AddDays(-1),
    };

    private static Meter TestMeter(int id, int owner, int zone, string status = MeterStatus.Active) => new()
    {
        MeterId = id, MeterNumber = $"M-{id}", OwnerId = owner, ZoneId = zone,
        Status = status, Address = "Test address", TariffCategory = TariffCategory.Domestic,
    };

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }

    private sealed class RecordingPublisher : IMeterCommandPublisher
    {
        public IServiceProvider Services { get; set; } = null!;
        public List<int> Attempted { get; } = [];
        public bool PublishedBeforeCommit { get; private set; }

        public async Task<bool> TryPublishAsync(int commandId, CancellationToken ct)
        {
            Attempted.Add(commandId);
            await using var scope = Services.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
            PublishedBeforeCommit |= !await db.MeterCommands.AnyAsync(c => c.MeterCommandId == commandId, ct);
            return false;
        }
    }
}
