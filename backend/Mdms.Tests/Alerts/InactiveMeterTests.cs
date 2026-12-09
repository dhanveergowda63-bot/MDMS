using Mdms.Api.Features.Alerts;
using Mdms.Data.Entities;

namespace Mdms.Tests.Alerts;

public class InactiveMeterTests
{
    private static readonly DateTimeOffset Reference = new(2026, 12, 4, 12, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(-1, false)]
    [InlineData(0, true)]
    [InlineData(1, true)]
    public void Inactivity_qualifies_at_or_after_the_threshold(int secondsFromCutoff, bool expected)
    {
        var status = new ScheduledAlertEvaluator.InactivityStatus(4, "M-1004", 1, null, Reference, 9142, 72);
        var now = Reference.AddHours(72).AddSeconds(secondsFromCutoff);

        Assert.Equal(expected, status.CreateCandidate(now) is not null);
    }

    [Fact]
    public void Latest_reading_after_activation_defines_a_warning_reading_episode()
    {
        var status = new ScheduledAlertEvaluator.InactivityStatus(4, "M-1004", 1, Reference.AddDays(-1), Reference, 9142, 72);

        Assert.Equal((Reference, "4:reading:9142"), status.Episode!.Value);

        var candidate = Assert.IsType<AutomaticAlertCandidate>(status.CreateCandidate(Reference.AddHours(72)));
        Assert.Equal(AlertType.InactiveMeter, candidate.Type);
        Assert.Equal(AlertSeverity.Warning, candidate.Severity);
        Assert.Equal("InactiveMeterOccurrence", candidate.OccurrenceResource);
        Assert.Equal("4:reading:9142", candidate.OccurrenceId);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Activation_starts_a_full_grace_period_even_with_an_older_reading(bool hasOlderReading)
    {
        var status = new ScheduledAlertEvaluator.InactivityStatus(4, "M-1004", 1, Reference,
            hasOlderReading ? Reference.AddDays(-7) : null, hasOlderReading ? 9142 : null, 72);
        var expectedKey = $"4:activation:{Reference.UtcTicks}";

        Assert.Equal((Reference, expectedKey), status.Episode!.Value);
        Assert.Null(status.CreateCandidate(Reference.AddHours(72).AddTicks(-10)));

        var candidate = Assert.IsType<AutomaticAlertCandidate>(status.CreateCandidate(Reference.AddHours(72)));
        Assert.Equal(expectedKey, candidate.OccurrenceId);
        Assert.Equal(AlertSeverity.Warning, candidate.Severity);
    }
}
