using System.Globalization;
using Mdms.Api.Features.Alerts;
using Mdms.Data.Entities;

namespace Mdms.Tests.Alerts;

public class LowConsumptionTests
{
    private static readonly HighConsumptionOptions Settings = new();
    private static readonly DateOnly Day = new(2026, 12, 7);
    private static readonly DateTimeOffset Start = new(2026, 12, 6, 18, 30, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset End = new(2026, 12, 7, 18, 30, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(0, true)]
    [InlineData(1999, true)]
    [InlineData(2000, false)]
    [InlineData(2001, false)]
    public void Complete_day_requires_consumption_strictly_below_threshold(int milliKwh, bool expected)
    {
        var total = CoveredDay() with { DailyKwh = milliKwh / 1000m };

        Assert.Equal(expected, total.Qualifies(Settings));
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0)]
    [InlineData(-1)]
    public void Non_positive_or_missing_threshold_does_not_qualify(int? threshold)
    {
        var total = CoveredDay() with { Threshold = threshold, DailyKwh = 0m };

        Assert.False(total.Qualifies(Settings));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Both_midnight_neighbors_are_required(bool missingOpening)
    {
        var total = missingOpening
            ? CoveredDay() with { PreviousAt = null }
            : CoveredDay() with { FollowingAt = null };

        Assert.False(total.Qualifies(Settings));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void A_day_without_two_in_day_readings_does_not_qualify(int count)
    {
        var total = CoveredDay() with { SampleCount = count };

        Assert.False(total.Qualifies(Settings));
    }

    [Fact]
    public void Exact_boundary_and_internal_gap_limits_qualify()
    {
        Assert.True(CoveredDay().Qualifies(Settings));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_midnight_gap_over_sixty_seconds_does_not_qualify(bool openingBoundary)
    {
        var total = openingBoundary
            ? CoveredDay() with { PreviousAt = Start.AddMinutes(-1).AddTicks(-10) }
            : CoveredDay() with { FollowingAt = End.AddTicks(10) };

        Assert.False(total.Qualifies(Settings));
    }

    [Fact]
    public void An_internal_gap_over_one_hundred_twenty_seconds_does_not_qualify()
    {
        var total = CoveredDay() with { MaxGapSeconds = 120.000001m };

        Assert.False(total.Qualifies(Settings));
    }

    [Theory]
    [InlineData(-1, 6)]
    [InlineData(0, 6)]
    [InlineData(599, 6)]
    [InlineData(600, 7)]
    public void The_IST_day_enters_the_lookback_at_the_exact_grace_cutoff(int secondsAfterMidnight, int latestDay)
    {
        var days = ScheduledAlertEvaluator.CompletedDays(End.AddSeconds(secondsAfterMidnight), Settings);

        Assert.Equal(new[] { new DateOnly(2026, 12, latestDay - 1), new DateOnly(2026, 12, latestDay) }, days);
    }

    [Fact]
    public void Query_limits_evaluation_to_active_meters_activated_by_the_start_of_a_completed_day()
    {
        var now = End.AddMinutes(10);
        var query = ScheduledAlertEvaluator.BuildLowTotalsQuery([new MeterAlertDay(127, Day)], now, Settings);
        var sql = query.ToString(CultureInfo.InvariantCulture);

        Assert.Contains("WHERE m.status = Active", sql);
        Assert.Contains("m.activated_at IS NULL OR m.activated_at <= requested.start_utc", sql);
        Assert.Contains("requested.end_utc <=", sql);
        Assert.Equal(new[] { now, End }, query.GetArguments().OfType<DateTimeOffset>());
    }

    [Fact]
    public void Query_uses_the_closing_successor_for_coverage_without_adding_its_energy()
    {
        var query = ScheduledAlertEvaluator.BuildLowTotalsQuery([new MeterAlertDay(127, Day)], End.AddMinutes(10), Settings);

        Assert.Collection(query.GetArguments().OfType<DateTimeOffset[]>(),
            starts => Assert.Equal(Start, Assert.Single(starts)),
            ends => Assert.Equal(End, Assert.Single(ends)));
        Assert.Contains("daily.daily_kwh, daily.sample_count", query.Format);
        Assert.Contains("SUM(r.consumption_kwh)", query.Format);
        Assert.Contains("read_at >= requested.start_utc AND read_at < requested.end_utc", query.Format);
        Assert.Matches(@"SELECT read_at FROM meter_readings\s+WHERE meter_id = m\.meter_id AND read_at >= requested\.end_utc AND read_at <=", query.Format);
    }

    [Fact]
    public void Candidate_is_info_with_a_meter_and_IST_day_occurrence()
    {
        var candidate = CoveredDay().ToCandidate();

        Assert.Equal(AlertType.LowConsumption, candidate.Type);
        Assert.Equal(AlertSeverity.Info, candidate.Severity);
        Assert.Equal("LowConsumptionOccurrence", candidate.OccurrenceResource);
        Assert.Equal("127:2026-12-07", candidate.OccurrenceId);
    }

    private static ScheduledAlertEvaluator.LowDailyTotal CoveredDay() => new(
        127, "M-11000001", 1, Day, 2m, 1m, 721,
        Start.AddMinutes(-1), Start, End.AddMinutes(-1), End, 120m);
}
