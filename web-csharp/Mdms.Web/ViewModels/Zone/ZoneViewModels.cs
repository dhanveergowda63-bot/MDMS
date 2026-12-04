using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Alerts;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.ViewModels.Shared;

namespace Mdms.Web.ViewModels.Zone;

public sealed record ZoneDashboardViewModel(
    ZoneDto Zone,
    IReadOnlyList<StatCardViewModel> Cards,
    DonutViewModel MeterStatus,
    IReadOnlyList<AlertDto> RecentAlerts);

public sealed record ZoneMetersViewModel(
    string ZoneName, PagedResult<MeterDto> Meters, string? Search, string? Status, string? Tariff, string? Sort);

public sealed record ZoneMeterDetailsViewModel(
    MeterDto Meter, UserDto Owner, IReadOnlyList<MeterDto> OwnerMeters, IReadOnlyList<AlertDto> Alerts, TimeChartViewModel Usage);

public sealed record ZoneUsersViewModel(string ZoneName, PagedResult<UserDto> Users, string? Search, string? Status, string? Sort);

public sealed record ZoneReportsViewModel(
    string ZoneName,
    IReadOnlyList<StatCardViewModel> Cards,
    DonutViewModel MeterStatus,
    BarChartViewModel MetersByTariff,
    BarChartViewModel AlertsBySeverity,
    TimeChartViewModel Consumption,
    ZoneConsumptionReportViewModel Report);

/// <summary>
/// The consumption report on Reports: a chosen period (?from=&amp;to=, at most one year) and,
/// optionally, some meters of the zone (?meters=1&amp;meters=2). Errors are per field (from, to, meters);
/// when there are any, no data is loaded and <see cref="Chart"/> is null.
/// </summary>
public sealed record ZoneConsumptionReportViewModel(
    DateOnly From,
    DateOnly To,
    IReadOnlyList<MeterDto> ZoneMeters,
    IReadOnlyList<int> SelectedMeterIds,
    IReadOnlyDictionary<string, string> Errors,
    IReadOnlyList<StatCardViewModel> Cards,
    TrendChartViewModel? Chart)
{
    public const int MaxMeters = 10;
    public string? Error(string field) => Errors.GetValueOrDefault(field);
}

public sealed record ZoneAlertsViewModel(
    string ZoneName, PagedResult<AlertDto> Alerts, string? Search, string? Severity, string? Status, string? Sort);

/// <summary>The Settings form. Rules match the React app's zone settings validation.</summary>
public sealed class ZoneSettingsForm : IValidatableObject
{
    [Required(ErrorMessage = "Enter a value")]
    [Range(1, 10000, ErrorMessage = "Enter a value between 1 and 10,000")]
    public decimal? HighConsumptionKwh { get; set; }

    [Required(ErrorMessage = "Enter a value")]
    [Range(0, 10000, ErrorMessage = "Enter a value between 0 and 10,000")]
    public decimal? LowConsumptionKwh { get; set; }

    [Required(ErrorMessage = "Enter a value")]
    [Range(1, 100, ErrorMessage = "Enter a whole number between 1 and 100")]
    public int? AbnormalReadingsPerDay { get; set; }

    [Required(ErrorMessage = "Enter a value")]
    [Range(1, 720, ErrorMessage = "Enter a whole number of hours between 1 and 720")]
    public int? InactiveMeterHours { get; set; }

    public bool Email { get; set; }
    public bool Sms { get; set; }
    public bool InApp { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        if (HighConsumptionKwh is decimal high && LowConsumptionKwh is decimal low && low >= high)
            yield return new ValidationResult("Must be lower than the high consumption threshold", [nameof(LowConsumptionKwh)]);
        if (!Email && !Sms && !InApp)
            yield return new ValidationResult("Choose at least one channel", [nameof(InApp)]);
    }
}

public sealed record ZoneSettingsViewModel(string ZoneName, ZoneSettingsForm Form);

/// <summary>
/// The CSV import page in its three states: upload (no Preview), preview (Preview + the file kept in
/// Content as base64 for the confirm step) and done (Result).
/// </summary>
public sealed record ImportViewModel(
    string Kind,
    string ZoneName,
    Mdms.Contracts.Imports.ImportPreviewDto? Preview = null,
    string? Content = null,
    string? FileName = null,
    Mdms.Contracts.Imports.ImportResultDto? Result = null,
    string? Error = null);
