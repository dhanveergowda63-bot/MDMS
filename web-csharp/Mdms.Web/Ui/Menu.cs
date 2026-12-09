using Mdms.Web.Infrastructure.Auth;

namespace Mdms.Web.Ui;

public sealed record MenuItem(string Label, string Url, string Icon);

/// <summary>The sidebar of each role.</summary>
public static class Menu
{
    private static readonly MenuItem[] Customer =
    [
        new("Dashboard", "/user/dashboard", "dashboard"),
        new("Bills & Payments", "/user/bills", "receipt"),
        new("Payment History", "/user/payments", "receipt"),
        new("Meter Data", "/user/meter-data", "gauge"),
        new("Alerts & Notifications", "/user/alerts", "bell"),
    ];

    private static readonly MenuItem[] ZoneAdmin =
    [
        new("Dashboard", "/zone/dashboard", "dashboard"),
        new("Meter Management", "/zone/meters", "gauge"),
        new("Meter Commands", "/zone/meter-commands", "zap"),
        new("User Management", "/zone/users", "users"),
        new("Reports & Analytics", "/zone/reports", "chart"),
        new("Alerts", "/zone/alerts", "bell"),
        new("Settings", "/zone/settings", "settings"),
    ];

    private static readonly MenuItem[] Enterprise =
    [
        new("Dashboard", "/enterprise/dashboard", "dashboard"),
        new("Zone Management", "/enterprise/zones", "map"),
        new("Meter Management", "/enterprise/meters", "gauge"),
        new("Meter Commands", "/enterprise/meter-commands", "zap"),
        new("User & Role Management", "/enterprise/users", "users"),
        new("Reports & Analytics", "/enterprise/reports", "chart"),
        new("Billing", "/enterprise/billing", "receipt"),
        new("Alerts", "/enterprise/alerts", "bell"),
        new("Audit Logs", "/enterprise/audit-logs", "list"),
        new("Settings", "/enterprise/settings", "settings"),
    ];

    public static IReadOnlyList<MenuItem> For(string role) => role switch
    {
        Roles.Enterprise => Enterprise,
        Roles.ZoneAdmin => ZoneAdmin,
        _ => Customer,
    };

    /// <summary>Highlights the menu item for the current page, including its detail pages.</summary>
    public static bool IsActive(MenuItem item, string path) =>
        path.Equals(item.Url, StringComparison.OrdinalIgnoreCase)
        || path.StartsWith(item.Url + "/", StringComparison.OrdinalIgnoreCase);
}
