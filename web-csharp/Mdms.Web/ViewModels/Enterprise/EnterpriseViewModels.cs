using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Alerts;
using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.ViewModels.Enterprise;

public sealed record EnterpriseDashboardViewModel(
    IReadOnlyList<StatCardViewModel> Cards,
    IReadOnlyList<StatCardViewModel> BillingCards,
    BarChartViewModel ConsumptionByZone,
    IReadOnlyList<AlertDto> RecentCritical,
    IReadOnlyList<ZoneDto> Zones,
    ZoneMapViewModel ZoneMap,
    string? RecentCriticalError,
    IReadOnlyDictionary<int, int>? UnresolvedCriticalByZone);

public sealed record ZonesViewModel(PagedResult<ZoneDto> Zones, string? Search, string? Status, string? Sort);

public sealed record ZoneDetailsViewModel(
    ZoneDto Zone,
    IReadOnlyList<StatCardViewModel> Cards,
    PagedResult<MeterDto>? Meters,
    PagedResult<UserDto>? Customers,
    string? Search, string? Status, string Sort);

public sealed record EnterpriseMetersViewModel(
    PagedResult<MeterDto> Meters, IReadOnlyList<SelectOption> Zones,
    string? Search, int? ZoneId, string? Status, string? Tariff, string? Sort);

public sealed record EnterpriseUsersViewModel(
    PagedResult<UserDto> Users, IReadOnlyList<SelectOption> Zones, DonutViewModel YearSplit, int Year,
    IReadOnlyList<int> Years, string? Search, string? Role, string? Status, int? ZoneId, string? Sort);

public sealed record ZoneComparisonRow(ZoneDto Zone, int OpenAlerts, int CriticalAlerts);

public sealed record EnterpriseReportsViewModel(
    IReadOnlyList<StatCardViewModel> Cards,
    BarChartViewModel MetersPerZone,
    BarChartViewModel OpenAlertsPerZone,
    IReadOnlyList<ZoneComparisonRow> Rows,
    TimeChartViewModel Consumption);

public sealed record EnterpriseAlertsViewModel(
    PagedResult<AlertDto> Alerts, IReadOnlyList<SelectOption> Zones,
    string? Search, int? ZoneId, string? Severity, string? Status, string? Sort, string? Type, bool AlertsUnavailable);

/// <summary>One billing month: "2026-11", its label, the month options and the summary cards.</summary>
public sealed record EnterpriseBillingViewModel(
    string Month, string MonthLabel, IReadOnlyList<SelectOption> Months,
    IReadOnlyList<StatCardViewModel> Cards, string? Error);

public sealed record AuditLogsViewModel(
    PagedResult<AuditLogDto> Logs, AuditLogListQuery Filters);

/// <summary>The Settings & Configuration form.</summary>
public sealed class EnterpriseSettingsForm : IValidatableObject
{
    [Required(ErrorMessage = "Enter a value")]
    [Range(1, 120, ErrorMessage = "Enter a number of months between 1 and 120")]
    public int? MeterReadingsMonths { get; set; }

    [Required(ErrorMessage = "Enter a value")]
    [Range(1, 120, ErrorMessage = "Enter a number of months between 1 and 120")]
    public int? AlertsMonths { get; set; }

    [Required(ErrorMessage = "Enter a value")]
    [Range(5, 240, ErrorMessage = "Enter a number of minutes between 5 and 240")]
    public int? AutoLogoutMinutes { get; set; }

    [Required(ErrorMessage = "Enter a value")]
    [Range(30, 3650, ErrorMessage = "Enter a number of days between 30 and 3,650")]
    public int? AuditLogRetentionDays { get; set; }

    [Required(ErrorMessage = "Choose a time zone")]
    public string TimeZone { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a language")]
    public string DefaultLanguage { get; set; } = string.Empty;

    [Required(ErrorMessage = "Choose a currency")]
    public string Currency { get; set; } = string.Empty;

    public bool Email { get; set; }
    public bool Sms { get; set; }
    public bool InApp { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (!Email && !Sms && !InApp)
            yield return new ValidationResult("Choose at least one default channel", [nameof(InApp)]);
    }

    public static readonly SelectOption[] TimeZones =
    [
        new("Asia/Kolkata", "India Standard Time (Asia/Kolkata)"),
        new("Asia/Dubai", "Gulf Standard Time (Asia/Dubai)"),
        new("Asia/Singapore", "Singapore Time (Asia/Singapore)"),
        new("Europe/London", "London (Europe/London)"),
        new("UTC", "UTC"),
    ];

    public static readonly SelectOption[] Languages = [new("en", "English"), new("hi", "Hindi"), new("kn", "Kannada")];

    public static readonly SelectOption[] Currencies =
        [new("INR", "Indian rupee (INR)"), new("USD", "US dollar (USD)"), new("EUR", "Euro (EUR)"), new("AED", "UAE dirham (AED)")];
}
