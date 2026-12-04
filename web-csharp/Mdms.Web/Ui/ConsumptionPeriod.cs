using System.Globalization;

namespace Mdms.Web.Ui;

/// <summary>
/// The Day / Week / Month / Year switch of the consumption charts (?range=day|week|month|year).
/// Every period ends at <see cref="Anchor"/>, the latest day with readings, so a chart is never
/// empty just because today has no data yet.
/// Day = 24 hours, Week = 7 days, Month = Week 1–5 of the anchor's month, Year = the last 12 months.
/// </summary>
public sealed record ConsumptionPeriod(string Range, DateOnly Anchor)
{
    public const string Day = "day", Week = "week", Month = "month", Year = "year";
    public static readonly IReadOnlyList<(string Value, string Label)> Ranges =
        [(Day, "Day"), (Week, "Week"), (Month, "Month"), (Year, "Year")];

    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;

    /// <summary>An unknown or missing range falls back to Month.</summary>
    public static ConsumptionPeriod Create(string? range, DateOnly anchor) =>
        new(UrlState.Allowed(range, Day, Week, Month, Year) ?? Month, anchor);

    public bool IsHourly => Range == Day;

    /// <summary>First day loaded from the API.</summary>
    public DateOnly From => Range switch
    {
        Day => Anchor,
        Week => Anchor.AddDays(-6),
        Month => new DateOnly(Anchor.Year, Anchor.Month, 1),
        _ => new DateOnly(Anchor.Year, Anchor.Month, 1).AddMonths(-11),
    };

    /// <summary>Last day loaded from the API (the API allows at most 366 days).</summary>
    public DateOnly To => Range == Month
        ? new DateOnly(Anchor.Year, Anchor.Month, DateTime.DaysInMonth(Anchor.Year, Anchor.Month))
        : Anchor;

    /// <summary>"24 Nov 2026", "18 – 24 Nov 2026", "Nov 2026", "Dec 2025 – Nov 2026".</summary>
    public string Description => Range switch
    {
        Day => Format.Date(Anchor),
        Week => $"{From.ToString("dd MMM", Invariant)} – {Format.Date(To)}",
        Month => Format.Month(Anchor),
        _ => $"{Format.Month(From)} – {Format.Month(To)}",
    };

    public IReadOnlyList<string> Labels => Range switch
    {
        Day => Enumerable.Range(0, 24).Select(h => $"{h:00}:00").ToList(),
        Week => Enumerable.Range(0, 7).Select(i => From.AddDays(i).ToString("ddd dd", Invariant)).ToList(),
        Month => Enumerable.Range(0, WeeksInMonth).Select(w => $"Week {w + 1}").ToList(),
        _ => Enumerable.Range(0, 12).Select(i => From.AddMonths(i).ToString("MMM yy", Invariant)).ToList(),
    };

    /// <summary>Days 1–7 are Week 1, 8–14 Week 2 … 29–31 Week 5 (February in a normal year has 4).</summary>
    private int WeeksInMonth => (DateTime.DaysInMonth(Anchor.Year, Anchor.Month) + 6) / 7;

    /// <summary>Adds daily values into the buckets of this period (Week, Month or Year).</summary>
    public decimal[] Bucket(IEnumerable<(DateOnly Day, decimal Kwh)> days)
    {
        var values = new decimal[Labels.Count];
        foreach ((DateOnly day, decimal kwh) in days)
        {
            if (day < From || day > To) continue;
            int index = Range switch
            {
                Week => day.DayNumber - From.DayNumber,
                Month => (day.Day - 1) / 7,
                Year => (day.Year - From.Year) * 12 + day.Month - From.Month,
                _ => -1,
            };
            if (index >= 0 && index < values.Length) values[index] += kwh;
        }
        return values;
    }

    /// <summary>Adds hourly values into 24 buckets (Day).</summary>
    public static decimal[] BucketHours(IEnumerable<(int Hour, decimal Kwh)> hours)
    {
        var values = new decimal[24];
        foreach ((int hour, decimal kwh) in hours)
        {
            if (hour is >= 0 and < 24) values[hour] += kwh;
        }
        return values;
    }
}
