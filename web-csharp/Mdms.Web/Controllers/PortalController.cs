using Microsoft.AspNetCore.Mvc;
using Mdms.Web.Models;
using Mdms.Web.Services;

namespace Mdms.Web.Controllers;

public sealed class PortalController(MdmsApiClient api) : Controller
{
    private static readonly IReadOnlyDictionary<string, NavigationItem[]> Menus = new Dictionary<string, NavigationItem[]>
    {
        ["user"] = [new("Dashboard", "/user/dashboard", "⌂"), new("Bills & Payments", "/user/bills", "▤"), new("Meter Data", "/user/meter-data", "◉"), new("Alerts", "/user/alerts", "♧")],
        ["zone"] = [new("Dashboard", "/zone/dashboard", "⌂"), new("Meter Management", "/zone/meters", "◉"), new("User Management", "/zone/users", "♙"), new("Reports & Analytics", "/zone/reports", "▥"), new("Alerts", "/zone/alerts", "♧"), new("Settings", "/zone/settings", "⚙")],
        ["enterprise"] = [new("Dashboard", "/enterprise/dashboard", "⌂"), new("Zone Management", "/enterprise/zones", "⌖"), new("Meter Management", "/enterprise/meters", "◉"), new("User & Role Management", "/enterprise/users", "♙"), new("Reports & Analytics", "/enterprise/reports", "▥"), new("Alerts", "/enterprise/alerts", "♧"), new("Audit Logs", "/enterprise/audit-logs", "▤"), new("Settings", "/enterprise/settings", "⚙")]
    };

    private static readonly IReadOnlyDictionary<string, (string Title, string Subtitle, string Endpoint)> Pages = new Dictionary<string, (string, string, string)>
    {
        ["dashboard"] = ("Dashboard", "A clear view of your meter data and activity.", ""),
        ["bills"] = ("Bills & Payments", "Review your billing history and payment status.", "api/bills"),
        ["meter-data"] = ("Meter Data", "Explore readings and consumption over time.", "api/meters"),
        ["alerts"] = ("Alerts", "Review recent alerts and notifications.", "api/alerts"),
        ["meters"] = ("Meter Management", "Meters assigned to your service area.", "api/meters"),
        ["users"] = ("User Management", "Customers and administrators in the system.", "api/customers"),
        ["reports"] = ("Reports & Analytics", "Consumption summaries and trends.", "api/dashboard/zone"),
        ["settings"] = ("Settings", "Configuration for your MDMS workspace.", "api/settings/zone"),
        ["zones"] = ("Zone Management", "Manage and review service zones.", "api/zones"),
        ["audit-logs"] = ("Audit Logs", "Review system activity and outcomes.", "api/audit-logs")
    };

    [HttpGet("/")]
    [HttpGet("/login")]
    public IActionResult Login() => View();

    [HttpGet("/forgot-password")]
    public IActionResult ForgotPassword() => View();

    [HttpGet("/check-email")]
    public IActionResult CheckEmail() => View();

    [HttpGet("/reset-password/{token}")]
    public IActionResult ResetPassword(string token) => View();

    [HttpGet("/password-updated")]
    public IActionResult PasswordUpdated() => View();

    [HttpGet("/maintenance")]
    public IActionResult Maintenance() => View();

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View();

    [HttpGet("/profile")]
    public IActionResult Profile(string role = "enterprise")
    {
        if (!Menus.ContainsKey(role)) role = "enterprise";
        var menu = Menus[role];
        var model = new PortalViewModel
        {
            Role = role,
            RoleLabel = role switch { "user" => "End-user", "zone" => "Zone admin", _ => "Enterprise" },
            PageTitle = "Profile & Settings",
            Subtitle = "Manage your profile, security and notification preferences.",
            CurrentPath = "/profile",
            Navigation = menu,
            ApiEndpoint = "api/profile"
        };
        return View("Index", model);
    }

    [HttpGet("/error")]
    public IActionResult Error() => View("Error");

    [HttpGet("/{role}/{**page}")]
    public async Task<IActionResult> Index(string role, string? page, CancellationToken cancellationToken)
    {
        role = role.ToLowerInvariant();
        if (!Menus.TryGetValue(role, out var menu)) return NotFound();
        var parts = (page ?? "dashboard").Split('/', StringSplitOptions.RemoveEmptyEntries);
        var slug = parts.FirstOrDefault() ?? "dashboard";
        if (!Pages.TryGetValue(slug, out var definition)) return NotFound();
        var endpoint = definition.Endpoint;
        if (parts.Length > 1 && slug == "bills") endpoint = $"api/bills/{Uri.EscapeDataString(parts[1])}";
        if (parts.Length > 1 && slug == "meters") endpoint = $"api/meters/{Uri.EscapeDataString(parts[1])}";
        if (parts.Length > 1 && slug == "zones") endpoint = $"api/zones/{Uri.EscapeDataString(parts[1])}";
        if (slug == "dashboard") endpoint = role switch { "user" => "api/dashboard/end-user", "zone" => "api/dashboard/zone", _ => "api/dashboard/enterprise" };
        if (slug == "settings") endpoint = role == "enterprise" ? "api/settings/enterprise" : "api/settings/zone";
        var model = new PortalViewModel
        {
            Role = role,
            RoleLabel = role switch { "user" => "End-user", "zone" => "Zone admin", _ => "Enterprise" },
            PageTitle = (slug, parts.Length > 1) switch { ("bills", true) => "Bill Details", ("meters", true) => "Meter Details", ("zones", true) => "Zone Details", _ => definition.Title },
            Subtitle = definition.Subtitle,
            CurrentPath = "/" + role + "/" + (page ?? "dashboard"),
            Navigation = menu,
            ApiEndpoint = endpoint
        };
        if (!string.IsNullOrWhiteSpace(endpoint))
        {
            try { model.ApiData = await api.GetAsync(endpoint, cancellationToken); }
            catch (HttpRequestException) { model.ApiError = "The MDMS API is not available yet. Start the shared backend and try again."; }
            catch (TaskCanceledException) { model.ApiError = "The MDMS API did not respond in time. Try again."; }
        }
        return View(model);
    }

    [HttpPost("/login")]
    [ValidateAntiForgeryToken]
    public IActionResult Login(string role)
    {
        var destination = role switch { "user" => "/user/dashboard", "zone" => "/zone/dashboard", _ => "/enterprise/dashboard" };
        return Redirect(destination);
    }
}
