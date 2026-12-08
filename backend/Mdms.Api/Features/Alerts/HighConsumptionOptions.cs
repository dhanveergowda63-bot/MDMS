using System.ComponentModel.DataAnnotations;

namespace Mdms.Api.Features.Alerts;

public sealed class HighConsumptionOptions
{
    public const string SectionName = "AlertEvaluation";
    public bool Enabled { get; init; }
    public bool AbnormalReadingEnabled { get; init; }

    [Range(1, int.MaxValue)]
    public int MinimumReadingIntervalSeconds { get; init; } = 10;

    [Range(0, int.MaxValue)]
    public int ReadingIntervalToleranceSeconds { get; init; } = 1;

    [Range(10, 3600)]
    public int RecoveryIntervalSeconds { get; init; } = 60;

    [Range(1, 7)]
    public int RecoveryLookbackDays { get; init; } = 2;

    [Range(1, 500)]
    public int BatchSize { get; init; } = 100;

    [Range(0, 1440)]
    public int LowConsumptionGraceMinutes { get; init; } = 10;

    [Range(1, 3600)]
    public int LowConsumptionBoundaryGapSeconds { get; init; } = 60;

    [Range(1, 21600)]
    public int LowConsumptionMaxGapSeconds { get; init; } = 120;
}

internal readonly record struct MeterAlertDay(int MeterId, DateOnly IstDate)
{
    private static readonly TimeSpan Ist = TimeSpan.FromHours(5.5);

    public string OccurrenceId => FormattableString.Invariant($"{MeterId}:{IstDate:yyyy-MM-dd}");

    public static DateOnly DateInIst(DateTimeOffset instant) => DateOnly.FromDateTime(instant.ToOffset(Ist).DateTime);

    public static DateTimeOffset StartUtc(DateOnly day) => day == DateOnly.MinValue
        ? DateTimeOffset.MinValue
        : new DateTimeOffset(day.ToDateTime(TimeOnly.MinValue), Ist).ToUniversalTime();

    public static DateTimeOffset EndUtc(DateOnly day) => day == DateOnly.MaxValue
        ? DateTimeOffset.MaxValue
        : StartUtc(day.AddDays(1));
}
