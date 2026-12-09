using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;
using Mdms.Contracts.Auth;
using Mdms.Contracts.Common;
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
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace Mdms.Tests.Mvc;

public sealed class LogoutAndStatusPageTests : IAsyncLifetime
{
    private const string TokenField = "__RequestVerificationToken";
    private static readonly Uri FixtureApi = new("http://fixture.invalid/");
    private readonly ApiFixture _api = new();
    private readonly MutableClock _clock = new();
    private readonly CookieContainer _cookies = new();
    private WebApplication _app = null!;
    private HttpClient _client = null!;

    public async Task InitializeAsync()
    {
        var builder = WebApplication.CreateBuilder(new WebApplicationOptions
        {
            ApplicationName = typeof(AccountController).Assembly.GetName().Name,
            EnvironmentName = "Development",
        });
        builder.Logging.ClearProviders();
        builder.WebHost.UseUrls("http://127.0.0.1:0");
        builder.Configuration["ApiSettings:BaseUrl"] = FixtureApi.ToString();
        builder.Services.AddControllersWithViews().AddApplicationPart(typeof(MvcStatusProbeController).Assembly);
        builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();
        builder.Services.AddSingleton<TimeProvider>(_clock);
        builder.Services.AddSingleton<MvcStatusProbe>();
        builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(options =>
        {
            options.LoginPath = "/login";
            options.LogoutPath = "/logout";
            options.Cookie.Name = "mdms.auth";
            options.Events.OnValidatePrincipal = ApiSessionRefresher.ValidateAsync;
            var toLogin = options.Events.OnRedirectToLogin;
            options.Events.OnRedirectToLogin = context =>
            {
                context.RedirectUri = ApiSessionRefresher.LoginRedirectUri(context);
                return toLogin(context);
            };
        });
        builder.Services.AddAuthorization();
        builder.Services.AddMdmsApiClients(builder.Configuration);
        foreach (string name in new[] { nameof(AuthApiClient), nameof(NotificationsApiClient), nameof(MetersApiClient) })
            builder.Services.AddHttpClient(name).ConfigurePrimaryHttpMessageHandler(() => new FixtureHandler(_api));

        _app = builder.Build();
        _app.UseExceptionHandler("/error");
        _app.UseStatusCodePagesWithReExecute("/error/{0}");
        _app.UseRouting();
        _app.UseAuthentication();
        _app.UseAuthorization();
        _app.MapControllers();
        await _app.StartAsync();

        var addresses = _app.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!;
        _client = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false, CookieContainer = _cookies })
        {
            BaseAddress = new Uri(addresses.Addresses.Single()),
        };
    }

    [Theory]
    [InlineData(Roles.Enterprise)]
    [InlineData(Roles.ZoneAdmin)]
    [InlineData(Roles.Customer)]
    public async Task Logout_posts_a_valid_token_revokes_the_session_and_allows_signing_in_as_another_role(string role)
    {
        await SignInAsync(role);
        string form = await LogoutFormAsync();
        Assert.Contains("method=\"post\"", form);
        string token = VerificationToken(form);
        Assert.NotEmpty(token);
        Assert.True(HasAuthCookie());

        using var response = await PostFormAsync("/logout", (TokenField, token));
        Assert.Equal("/login", RedirectLocation(response).PathAndQuery);
        Assert.False(HasAuthCookie());
        Assert.Equal("fixture-refresh-" + role, Assert.Single(_api.Revocations));

        using var blocked = await _client.GetAsync("/notifications");
        Assert.Equal("/login", RedirectLocation(blocked).AbsolutePath);
        Assert.Contains("Login", await _client.GetStringAsync(response.Headers.Location));

        string nextRole = role == Roles.Customer ? Roles.Enterprise : Roles.Customer;
        await SignInAsync(nextRole);
        Assert.Contains("Fixture " + nextRole, await _client.GetStringAsync("/notifications"));
    }

    [Fact]
    public async Task Logout_still_clears_the_cookie_when_the_api_is_unavailable()
    {
        await SignInAsync(Roles.Enterprise);
        _api.FailRevocation = true;
        using var response = await PostFormAsync("/logout", (TokenField, VerificationToken(await LogoutFormAsync())));
        Assert.Equal("/login", RedirectLocation(response).PathAndQuery);
        Assert.False(HasAuthCookie());
        Assert.Single(_api.Revocations);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("invalid")]
    public async Task Missing_or_invalid_logout_antiforgery_token_returns_400_without_signing_out(string? token)
    {
        await SignInAsync(Roles.Enterprise);
        await LogoutFormAsync();
        using var response = token is null
            ? await PostFormAsync("/logout")
            : await PostFormAsync("/logout", (TokenField, token));
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("Request could not be completed", await response.Content.ReadAsStringAsync());
        Assert.True(HasAuthCookie());
        Assert.Empty(_api.Revocations);
    }

    [Fact]
    public async Task Get_logout_remains_disallowed_and_preserves_the_allow_header()
    {
        await SignInAsync(Roles.ZoneAdmin);
        using var response = await _client.GetAsync("/logout");
        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
        Assert.Contains("POST", response.Content.Headers.Allow);
        Assert.Contains("Method not allowed", await response.Content.ReadAsStringAsync());
        Assert.True(HasAuthCookie());
        Assert.Empty(_api.Revocations);
    }

    [Theory]
    [InlineData("/logout")]
    [InlineData("/LOGOUT/?next=1")]
    [InlineData("~/logout")]
    public async Task Old_logout_return_urls_do_not_redirect_login_or_the_timeout_page_to_a_post_only_route(string returnUrl)
    {
        string expiredPage = await _client.GetStringAsync("/session-expired?returnUrl=" + Uri.EscapeDataString(returnUrl));
        Assert.Contains("href=\"/login\"", expiredPage);
        Uri loginDestination = await SignInAsync(Roles.Enterprise, returnUrl);
        Assert.Equal("/enterprise/dashboard", loginDestination.PathAndQuery);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Logout_post_from_a_signed_out_or_idle_tab_cannot_become_a_login_return_url(bool idle)
    {
        var fields = Array.Empty<(string Name, string Value)>();
        if (idle)
        {
            await SignInAsync(Roles.ZoneAdmin);
            fields = [(TokenField, VerificationToken(await LogoutFormAsync()))];
            _clock.Advance(TimeSpan.FromMinutes(2));
        }

        using var response = await PostFormAsync("/logout", fields);
        Assert.Equal(idle ? "/session-expired" : "/login", RedirectLocation(response).PathAndQuery);
        Assert.False(HasAuthCookie());
        Assert.Equal(idle ? 1 : 0, _api.Revocations.Count);
    }

    [Fact]
    public async Task Dashboard_polling_does_not_extend_idle_time_and_expiry_offers_a_get_login()
    {
        await SignInAsync(Roles.Enterprise);
        _clock.SetUtcNow(DateTimeOffset.UtcNow);
        _clock.Advance(TimeSpan.FromSeconds(30));
        using var poll = await _client.GetAsync("/meters/42/readings/latest");
        Assert.Equal(HttpStatusCode.OK, poll.StatusCode);
        Assert.False(poll.Headers.Contains("Set-Cookie"));

        _clock.Advance(TimeSpan.FromSeconds(35));
        using var expired = await _client.GetAsync("/notifications");
        Uri expiryPage = RedirectLocation(expired);
        Assert.Equal("/session-expired", expiryPage.AbsolutePath);
        Assert.Equal("/notifications", QueryHelpers.ParseQuery(expiryPage.Query)["returnUrl"].ToString());
        Assert.False(HasAuthCookie());
        Assert.Equal("fixture-refresh-enterprise", Assert.Single(_api.Revocations));
        string html = await _client.GetStringAsync(expiryPage);
        Assert.Contains("Session expired", html);
        Assert.Contains("href=\"/login?returnUrl=%2Fnotifications\"", html);
        Assert.Equal("/notifications", (await SignInAsync(Roles.Enterprise)).AbsolutePath);
    }

    [Theory]
    [InlineData(400, "Request could not be completed")]
    [InlineData(403, "Access denied")]
    [InlineData(404, "Page not found")]
    [InlineData(405, "Method not allowed")]
    [InlineData(500, "Something went wrong")]
    public async Task Status_pages_keep_the_original_post_status_and_do_not_execute_the_original_action_twice(int code, string title)
    {
        using var response = await PostFormAsync($"/_tests/status/{code}");
        Assert.Equal(code, (int)response.StatusCode);
        Assert.Null(response.Headers.Location);
        string html = await response.Content.ReadAsStringAsync();
        Assert.Contains(title, html);
        Assert.DoesNotContain("Fixture exception", html);
        Assert.Equal(1, _app.Services.GetRequiredService<MvcStatusProbe>().Calls);
    }

    [Fact]
    public async Task Unmatched_post_remains_a_404_with_the_styled_error_page()
    {
        using var response = await PostFormAsync("/_tests/no-such-resource");
        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Contains("Page not found", await response.Content.ReadAsStringAsync());
    }

    private async Task<Uri> SignInAsync(string role, string returnUrl = "/notifications")
    {
        string html = await _client.GetStringAsync("/login?returnUrl=" + Uri.EscapeDataString(returnUrl));
        using var response = await PostFormAsync("/login", (TokenField, VerificationToken(html)),
            ("Email", role + "@example.test"), ("Password", "Fixture password"), ("ReturnUrl", returnUrl));
        return RedirectLocation(response);
    }

    private async Task<string> LogoutFormAsync()
    {
        string html = await _client.GetStringAsync("/notifications");
        string form = Regex.Match(html, @"<form\b[^>]*\baction=""/logout""[^>]*>[\s\S]*?</form>").Value;
        Assert.NotEmpty(form);
        return form;
    }

    private bool HasAuthCookie() => _cookies.GetCookies(_client.BaseAddress!)["mdms.auth"] is not null;

    private Uri RedirectLocation(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        return new Uri(_client.BaseAddress!, response.Headers.Location!);
    }

    private static string VerificationToken(string html) =>
        WebUtility.HtmlDecode(Regex.Match(html, @"name=""__RequestVerificationToken""[^>]*value=""([^""]+)""").Groups[1].Value);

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

    private sealed class MutableClock : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void SetUtcNow(DateTimeOffset now) => _now = now;
        public void Advance(TimeSpan offset) => _now += offset;
    }

    private sealed class ApiFixture
    {
        public ConcurrentQueue<string> Revocations { get; } = new();
        public bool FailRevocation { get; set; }
    }

    private sealed class FixtureHandler(ApiFixture api) : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
        {
            string path = request.RequestUri!.AbsolutePath;
            if (request.Method == HttpMethod.Post && path == "/api/v1/auth/login")
            {
                var login = (await request.Content!.ReadFromJsonAsync<LoginRequest>(ct))!;
                string role = login.Email.Split('@')[0];
                var expires = DateTimeOffset.UtcNow.AddHours(1);
                return Json(new LoginResponse
                {
                    Token = "fixture-access-" + role,
                    RefreshToken = "fixture-refresh-" + role,
                    ExpiresAt = expires,
                    RefreshExpiresAt = expires,
                    IdleTimeoutMinutes = 1,
                    User = new LoginUserDto { Id = 7, Name = "Fixture " + role, Email = login.Email, Role = role, ZoneId = 7 },
                });
            }
            if (request.Method == HttpMethod.Post && path == "/api/v1/auth/logout")
            {
                var logout = (await request.Content!.ReadFromJsonAsync<RefreshRequest>(ct))!;
                api.Revocations.Enqueue(logout.RefreshToken);
                return new HttpResponseMessage(api.FailRevocation ? HttpStatusCode.ServiceUnavailable : HttpStatusCode.NoContent);
            }
            if (request.Method == HttpMethod.Get && path == "/api/v1/notifications")
                return Json(new PagedResult<NotificationDto>([], 1, 6, 0));
            if (request.Method == HttpMethod.Get && path == "/api/v1/meters/42/readings/latest")
                return Json(new { });
            return new HttpResponseMessage(HttpStatusCode.NotFound);
        }

        private static HttpResponseMessage Json<T>(T value) =>
            new(HttpStatusCode.OK) { Content = JsonContent.Create(value) };
    }
}

public sealed class MvcStatusProbe
{
    public int Calls { get; set; }
}

public sealed class MvcStatusProbeController(MvcStatusProbe probe) : Controller
{
    [HttpPost("/_tests/status/{code:int}")]
    public IActionResult Post(int code)
    {
        probe.Calls++;
        return code == 500 ? throw new InvalidOperationException("Fixture exception") : StatusCode(code);
    }
}
