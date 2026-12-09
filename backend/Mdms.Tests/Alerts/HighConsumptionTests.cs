using Mdms.Api.Features.Alerts;
using Mdms.Data.Entities;

namespace Mdms.Tests.Alerts;

public class HighConsumptionTests
{
    [Theory]
    [InlineData(34999, false)]
    [InlineData(35000, false)]
    [InlineData(35001, true)]
    public void Daily_consumption_must_strictly_exceed_the_threshold(int milliKwh, bool expected)
    {
        var total = new HighConsumptionEvaluator.DailyTotal(127, "M-11000001", 1, new DateOnly(2026, 12, 8),
            35m, milliKwh / 1000m);

        Assert.Equal(expected, total.Qualifies());
    }

    [Fact]
    public void Candidate_is_critical_with_a_meter_and_IST_day_occurrence()
    {
        var readingAt = new DateTimeOffset(2026, 12, 7, 18, 30, 0, TimeSpan.Zero);
        var total = new HighConsumptionEvaluator.DailyTotal(127, "M-11000001", 1, MeterAlertDay.DateInIst(readingAt),
            35m, 35.001m);

        var candidate = total.ToCandidate();

        Assert.Equal(AlertType.HighConsumption, candidate.Type);
        Assert.Equal(AlertSeverity.Critical, candidate.Severity);
        Assert.Equal("HighConsumptionOccurrence", candidate.OccurrenceResource);
        Assert.Equal("127:2026-12-08", candidate.OccurrenceId);
    }
}
