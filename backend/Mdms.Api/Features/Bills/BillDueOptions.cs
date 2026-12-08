namespace Mdms.Api.Features.Bills;

/// <summary>Bound from "BillDueJob". Off by default so a teammate's API on the shared DB sends nothing.</summary>
public sealed class BillDueOptions
{
    public const string SectionName = "BillDueJob";

    public bool Enabled { get; set; }
    public int IntervalMinutes { get; set; } = 60;
    public int ReminderDaysBefore { get; set; } = 3;

    public bool IsValid() => IntervalMinutes is >= 1 and <= 1440 && ReminderDaysBefore is >= 0 and <= 28;
}