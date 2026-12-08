using Mdms.Api.Features.Bills;

namespace Mdms.Tests.Bills;

public class BillDueOptionsTests
{
    [Fact]
    public void Defaults_are_valid_and_the_job_is_off()
    {
        var options = new BillDueOptions();

        Assert.True(options.IsValid());
        Assert.False(options.Enabled);
    }

    [Theory]
    [InlineData(0, 3)]
    [InlineData(1441, 3)]
    [InlineData(60, -1)]
    [InlineData(60, 29)]
    public void Out_of_range_values_are_rejected(int intervalMinutes, int reminderDaysBefore)
    {
        var options = new BillDueOptions { IntervalMinutes = intervalMinutes, ReminderDaysBefore = reminderDaysBefore };

        Assert.False(options.IsValid());
    }
}
