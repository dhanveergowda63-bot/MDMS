using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Mdms.Contracts.Auth;
using Mdms.Contracts.Common;
using Mdms.Contracts.MeterCommands;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Notifications;
using Mdms.Web.Controllers;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mdms.Tests.Mvc;

public sealed class BulkMeterCommandNavigationTests : IAsyncLifetime
{
    private const string TokenField = "__RequestVerificationToken";
    private readonly ApiFixture _api = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(MeterCommandsController).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["ApiSettings:BaseUrl"] = "http://fixture.invalid/";
        builder.Services.AddControllersWithViews();
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.LoginPath = "/login";
            options.AccessDeniedPath = "/access-denied";
        });
        builder.Services.AddAuthorization();
        builder.Services.AddMdmsApiClients(builder.Configuration);
        foreach (string client in new[]
        {
            nameof(AuthApiClient), nameof(MetersApiClient), nameof(MeterCommandsApiClient), nameof(NotificationsApiClient),
        })
        {
            builder.Services.AddHttpClient(client).ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler(_api));
        }

        _app = builder.Build();
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        var addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
        {
            BaseAddress = new Uri(addresses.Addresses.Single()),
        };
    }

    [Theory]
    [InlineData(Roles.Enterprise, "enterprise", "Ping", 47, null)]
    [InlineData(Roles.ZoneAdmin, "zone", "LatestReading", 82, "7")]
    public async Task Rendered_form_posts_an_antiforgery_token_and_redirects_to_its_created_id(
        string role, string workspace, string type, int id, string? zone)
    {
        _api.CreatedId = id;
        await SignInAsync(role);
        string path = $"/{workspace}/meter-commands";
        string page = path + "?search=Fixture&page=2";
        string form = await ReadCommandFormAsync(page);
        Assert.Contains("method=\"post\"", form);
        Assert.Equal(page, Action(form));
        string token = VerificationToken(form);
        Assert.NotEmpty(token);
        var filters = QueryHelpers.ParseQuery(Assert.Single(_api.MeterQueries));
        Assert.Equal("Active", filters["status"].ToString());
        Assert.Equal(zone, filters.TryGetValue("zoneId", out var zoneValues) ? zoneValues.ToString() : null);
        Assert.Equal("2", filters["page"].ToString());
        Assert.Equal("Fixture", filters["search"].ToString());

        using var created = await PostFormAsync(Action(form),
            (TokenField, token), ("CommandType", type), ("MeterIds", "113"), ("MeterIds", "214"));
        Assert.Equal(HttpStatusCode.Redirect, created.StatusCode);
        Assert.Equal(path + "/" + id, created.Headers.Location?.OriginalString);
        var submission = Assert.Single(_api.Submissions);
        Assert.Equal(role, submission.Token);
        Assert.Equal(type, submission.Request.CommandType);
        Assert.Equal(new[] { 113, 214 }, submission.Request.MeterIds);

        string results = await _client.GetStringAsync(created.Headers.Location);
        Assert.Contains($"Command request #{id}", results);
        Assert.Contains("M-113", results);
        Assert.Contains("Queued", results);
        Assert.Contains($"href=\"{path}\"", results);
        Assert.Contains($"href=\"{path}/{id}\"", results);

        _api.Completed = true;
        string refreshed = await _client.GetStringAsync(created.Headers.Location);
        Assert.Contains("Fixture ping result", refreshed);
        Assert.Contains("Succeeded", refreshed);
        Assert.Equal(4, _api.ResultGets.Count);
        Assert.Single(_api.Submissions);
    }

    [Fact]
    public async Task Empty_selection_stays_on_the_form_without_calling_the_command_api()
    {
        await SignInAsync(Roles.Enterprise);
        const string page = "/enterprise/meter-commands";
        string form = await ReadCommandFormAsync(page);
        using var response = await PostFormAsync(Action(form), (TokenField, VerificationToken(form)), ("CommandType", "Ping"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        Assert.Contains("Pick at least one meter.", await response.Content.ReadAsStringAsync());
        Assert.Empty(_api.Submissions);
    }

    [Fact]
    public async Task Api_validation_remains_readable_if_no_active_meters_remain()
    {
        await SignInAsync(Roles.ZoneAdmin);
        string form = await ReadCommandFormAsync("/zone/meter-commands");
        _api.RejectSelection = true;
        using var response = await PostFormAsync(Action(form),
            (TokenField, VerificationToken(form)), ("CommandType", "LatestReading"), ("MeterIds", "113"));
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(response.Headers.Location);
        string page = await response.Content.ReadAsStringAsync();
        Assert.Contains("This meter is outside your scope.", page);
        Assert.Contains("No active meters found", page);
        Assert.Single(_api.Submissions);
    }

    [Fact]
    public async Task Posting_without_the_token_is_rejected_before_the_API_is_called()
    {
        await SignInAsync(Roles.Enterprise);
        string form = await ReadCommandFormAsync("/enterprise/meter-commands");
        Assert.NotEmpty(VerificationToken(form));
        using var response = await PostFormAsync(Action(form), ("CommandType", "Ping"), ("MeterIds", "113"));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_api.Submissions);
    }

    [Theory]
    [InlineData(Roles.Customer, "enterprise")]
    [InlineData(Roles.Customer, "zone")]
    [InlineData(Roles.Enterprise, "zone")]
    [InlineData(Roles.ZoneAdmin, "enterprise")]
    public async Task Form_and_results_still_require_the_correct_workspace_role(string role, string workspace)
    {
        await SignInAsync(role);
        string path = $"/{workspace}/meter-commands";
        foreach (string route in new[] { path, path + "/47" })
        {
            using var response = await _client.GetAsync(route);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/access-denied", response.Headers.Location?.OriginalString);
        }
        Assert.Empty(_api.MeterQueries);
        Assert.Empty(_api.ResultGets);
        Assert.Empty(_api.Submissions);
    }

    private async Task SignInAsync(string role)
    {
        string loginPage = await _client.GetStringAsync("/login");
        using var response = await PostFormAsync("/login", (TokenField, VerificationToken(loginPage)),
            ("Email", role + "@example.test"), ("Password", "Fixture password"));
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
    }

    private async Task<string> ReadCommandFormAsync(string path)
    {
        string html = await _client.GetStringAsync(path);
        string form = Regex.Match(html, @"<form\b[^>]*\bdata-pick-form[^>]*>[\s\S]*?</form>").Value;
        Assert.NotEmpty(form);
        return form;
    }

    private static string Action(string form) => WebUtility.HtmlDecode(Regex.Match(form, @"\baction=""([^""]+)""").Groups[1].Value);
    private static string VerificationToken(string form) =>
        WebUtility.HtmlDecode(Regex.Match(form, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value);

    private async Task<HttpResponseMessage> PostFormAsync(string path, params (string Name, string Value)[] fields)
    {
        using var body = new FormUrlEncodedContent(fields.Select(f => KeyValuePair.Create(f.Name, f.Value)));
        return await _client.PostAsync(path, body);
    }

    public async Task DisposeAsync()
    {
        _client?.Dispose();
        if (_app is not null) await _app.DisposeAsync();
    }

    private sealed class ApiFixture
    {
        public int CreatedId { get; set; } = 47;
        public bool Completed { get; set; }
        public bool RejectSelection { get; set; }
        public ConcurrentQueue<string> MeterQueries { get; } = new();
        public ConcurrentQueue<string> ResultGets { get; } = new();
        public ConcurrentQueue<(string? Token, CreateBulkCommandRequest Request)> Submissions { get; } = new();
    }

    private sealed class FixtureHandler(ApiFixture api) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string path = request.RequestUri!.AbsolutePath;
            string? token = request.Headers.Authorization?.Parameter;
            if (request.Method == HttpMethod.Post && path == "/api/v1/auth/login")
            {
                var login = (await request.Content!.ReadFromJsonAsync<LoginRequest>(ct))!;
                string role = login.Email.Split('@')[0];
                return Json(HttpStatusCode.OK, new LoginResponse
                {
                    Token = role,
                    ExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
                    RefreshExpiresAt = DateTimeOffset.UtcNow.AddHours(1),
                    User = new LoginUserDto { Id = 7, Name = "Fixture Admin", Email = login.Email, Role = role, ZoneId = 7 },
                });
            }

            if (path == "/api/v1/notifications")
                return Json(HttpStatusCode.OK, new PagedResult<NotificationDto>([], 1, 6, 0));

            if (path == "/api/v1/meters")
            {
                api.MeterQueries.Enqueue(request.RequestUri.Query);
                MeterDto[] items = api.RejectSelection ? [] :
                [
                    new() { Id = 113, MeterNumber = "M-113", Status = "Active" },
                    new() { Id = 214, MeterNumber = "M-214", Status = "Active" },
                ];
                return Json(HttpStatusCode.OK, new PagedResult<MeterDto>(items, 2, 50, items.Length));
            }

            if (request.Method == HttpMethod.Post && path == "/api/v1/meter-commands/bulk")
            {
                var selection = (await request.Content!.ReadFromJsonAsync<CreateBulkCommandRequest>(ct))!;
                api.Submissions.Enqueue((token, selection));
                return api.RejectSelection
                    ? Json(HttpStatusCode.BadRequest, new { errors = new { MeterIds = new[] { "This meter is outside your scope." } } })
                    : Json(HttpStatusCode.Created, Summary(selection));
            }

            string resultPath = $"/api/v1/meter-commands/{api.CreatedId}";
            if (request.Method == HttpMethod.Get && (path == resultPath || path == resultPath + "/commands") &&
                api.Submissions.TryPeek(out var submission))
            {
                api.ResultGets.Enqueue(path);
                return path == resultPath
                    ? Json(HttpStatusCode.OK, Summary(submission.Request))
                    : Json(HttpStatusCode.OK, submission.Request.MeterIds.Select(id => new MeterCommandDto
                    {
                        Id = id + 1000,
                        MeterId = id,
                        MeterNumber = $"M-{id}",
                        Status = api.Completed ? "Succeeded" : "Queued",
                        Result = api.Completed ? "Fixture ping result" : null,
                        Attempts = api.Completed ? 1 : 0,
                    }).ToArray());
            }

            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private BulkCommandSummaryDto Summary(CreateBulkCommandRequest selection) => new()
        {
            Id = api.CreatedId,
            CommandType = selection.CommandType,
            RequestedBy = "Fixture Admin",
            CreatedAt = DateTimeOffset.UtcNow,
            Total = selection.MeterIds.Count,
            Waiting = api.Completed ? 0 : selection.MeterIds.Count,
            Succeeded = api.Completed ? selection.MeterIds.Count : 0,
            Status = api.Completed ? "Completed" : "Running",
        };

        private static HttpResponseMessage Json<T>(HttpStatusCode status, T value) =>
            new(status) { Content = JsonContent.Create(value) };
    }
}
