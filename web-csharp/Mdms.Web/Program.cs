using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;

var builder = WebApplication.CreateBuilder(args);

if (builder.Environment.IsDevelopment() && builder.Configuration.GetValue<bool>("DataProtection:UseEphemeralKeys"))
    builder.Services.AddDataProtection().UseEphemeralDataProtectionProvider();

// PDF downloads (bills, zone report, audit log). Free for this project under the Community licence.
QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;

// Razor views + controllers. API failures become friendly error pages (ApiExceptionFilter).
builder.Services.AddControllersWithViews(options => options.Filters.Add<ApiExceptionFilter>());

// One typed HttpClient per API area; the base URL comes from ApiSettings:BaseUrl.
builder.Services.AddMdmsApiClients(builder.Configuration);
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddScoped<Mdms.Web.Services.ConsumptionCharts>();

// The signed-in user lives in an encrypted, HttpOnly cookie (id, name, role, zone).
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme)
    .AddCookie(options =>
    {
        options.LoginPath = "/login";
        options.LogoutPath = "/logout";
        options.AccessDeniedPath = "/access-denied";
        options.Cookie.Name = "mdms.auth";
        options.Cookie.HttpOnly = true;
        options.Cookie.SameSite = SameSiteMode.Lax;
        options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
        options.ExpireTimeSpan = TimeSpan.FromHours(8);
        options.SlidingExpiration = true;
        // Renews the API access token inside the cookie before it expires.
        options.Events.OnValidatePrincipal = ApiSessionRefresher.ValidateAsync;
        // Signed out by the Enterprise auto-logout: show Session expired instead of Login.
        var toLogin = options.Events.OnRedirectToLogin;
        options.Events.OnRedirectToLogin = context =>
        {
            if (context.HttpContext.Items.ContainsKey(ApiSessionRefresher.IdleExpiredItem))
            {
                var request = context.Request;
                context.RedirectUri = "/session-expired?returnUrl="
                    + Uri.EscapeDataString(request.PathBase + request.Path + request.QueryString);
            }
            return toLogin(context);
        };
    });

// One policy per area: a role can never open another role's pages.
builder.Services.AddAuthorizationBuilder()
    .AddPolicy(Policies.Customer, p => p.RequireRole(Roles.Customer))
    .AddPolicy(Policies.ZoneAdmin, p => p.RequireRole(Roles.ZoneAdmin))
    .AddPolicy(Policies.Enterprise, p => p.RequireRole(Roles.Enterprise));

var app = builder.Build();

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

// 404 and other empty error statuses show our own pages.
app.UseStatusCodePagesWithReExecute("/error/{0}");

app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();

app.Run();
