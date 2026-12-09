namespace Mdms.Web.ViewModels.Shared;

/// <summary>Fixed choices for filters. They match the values the API accepts.</summary>
public static class FilterOptions
{
    public static readonly SelectOption[] BillStatus = [new("Pending", "Pending"), new("Paid", "Paid"), new("Overdue", "Overdue")];

    public static readonly SelectOption[] MeterStatus = [new("Active", "Active"), new("Pending", "Pending"), new("Deactivated", "Deactivated")];

    public static readonly SelectOption[] Tariff = [new("Domestic", "Domestic"), new("Commercial", "Commercial"), new("Industrial", "Industrial")];

    public static readonly SelectOption[] UserStatus = [new("Active", "Active"), new("Deactivated", "Deactivated")];

    public static readonly SelectOption[] Severity = [new("Critical", "Critical"), new("Warning", "Warning"), new("Info", "Info")];

    public static readonly SelectOption[] AlertStatus =
        [new(AlertLinks.Unresolved, "Unresolved"), new("Open", "Open"), new("Acknowledged", "Acknowledged"), new("Resolved", "Resolved")];

    public static readonly SelectOption[] AlertType =
    [
        new("High consumption", "High consumption"),
        new("Low consumption", "Low consumption"),
        new("Abnormal reading", "Abnormal reading"),
        new("Inactive meter", "Inactive meter"),
        new("Tamper detected", "Tamper detected"),
    ];

    public static readonly SelectOption[] AuditStatus = [new("Success", "Success"), new("Failed", "Failed")];

    public static readonly SelectOption[] Roles =
    [
        new(Infrastructure.Auth.Roles.Enterprise, "Enterprise"),
        new(Infrastructure.Auth.Roles.ZoneAdmin, "Zone admin"),
        new(Infrastructure.Auth.Roles.Customer, "End-user"),
    ];

    public static string[] Values(SelectOption[] options) => options.Select(o => o.Value).ToArray();
}
