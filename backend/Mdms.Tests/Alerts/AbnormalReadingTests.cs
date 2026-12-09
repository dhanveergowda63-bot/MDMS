using System.Globalization;
using Mdms.Api.Features.Alerts;
using Mdms.Data.Entities;
using Microsoft.Extensions.Options;

namespace Mdms.Tests.Alerts;

public class AbnormalReadingTests
{
    private static readonly DateOnly Day = new(2026, 12, 8);
    private static readonly DateTimeOffset Midnight = new(2026, 12, 7, 18, 30, 0, TimeSpan.Zero);

    [Fact]
    public void Query_counts_positive_gaps_strictly_under_nine_seconds()
    {
        var minimumSeconds = AbnormalReadingEvaluator.EffectiveMinimumSeconds(new HighConsumptionOptions());
        var query = AbnormalReadingEvaluator.BuildFrequencyQuery([new MeterAlertDay(127, Day)], minimumSeconds);

        Assert.Equal(TimeSpan.FromSeconds(9), Assert.Single(query.GetArguments().OfType<TimeSpan>()));
        Assert.Matches(@"COUNT\(\*\) FILTER \(WHERE sample\.read_at > sample\.previous_at\s+AND sample\.read_at - sample\.previous_at < 00:00:09\)",
            query.ToString(CultureInfo.InvariantCulture));
    }

    [Theory]
    [InlineData(4, false)]
    [InlineData(5, true)]
    public void Four_events_are_allowed_and_five_qualify(int events, bool expected)
    {
        var total = new AbnormalReadingEvaluator.DailyFrequency(127, "M-11000001", 1, Day, 4, events);

        Assert.Equal(expected, total.Qualifies());
    }

    [Fact]
    public void Midnight_reading_queues_the_next_IST_day_and_the_query_can_look_back_for_its_predecessor()
    {
        var queue = new HighConsumptionWorkQueue(Options.Create(new HighConsumptionOptions { Enabled = true }));
        queue.Publish([
            new MeterReading { MeterId = 127, ReadAt = Midnight.AddTicks(-10) },
            new MeterReading { MeterId = 127, ReadAt = Midnight },
        ]);
        var days = queue.TakeBatch(2);

        Assert.Equal(new[] { Day.AddDays(-1), Day }, days.Select(key => key.IstDate));

        var query = AbnormalReadingEvaluator.BuildFrequencyQuery([days[1]], 9);

        Assert.Collection(query.GetArguments().OfType<DateTimeOffset[]>(),
            starts => Assert.Equal(Midnight, Assert.Single(starts)),
            ends => Assert.Equal(Midnight.AddDays(1), Assert.Single(ends)));
        Assert.Contains("r.read_at < requested.start_utc", query.Format);
        Assert.Contains("LAG(r.read_at, 1, predecessor.read_at) OVER (ORDER BY r.read_at)", query.Format);
        Assert.Contains("r.read_at >= requested.start_utc AND r.read_at < requested.end_utc", query.Format);
    }

    [Fact]
    public void Candidate_is_warning_with_a_meter_and_IST_day_occurrence()
    {
        var total = new AbnormalReadingEvaluator.DailyFrequency(127, "M-11000001", 1, Day, 4, 5);

        var candidate = total.ToCandidate(9);

        Assert.Equal(AlertType.AbnormalReading, candidate.Type);
        Assert.Equal(AlertSeverity.Warning, candidate.Severity);
        Assert.Equal("AbnormalReadingOccurrence", candidate.OccurrenceResource);
        Assert.Equal("127:2026-12-08", candidate.OccurrenceId);
    }
}
