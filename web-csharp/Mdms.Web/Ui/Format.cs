using System.Globalization;

namespace Mdms.Web.Ui;

/// <summary>How numbers, money and dates are shown (Indian format, India time).</summary>
public static class Format
{
    private static readonly CultureInfo India = CultureInfo.GetCultureInfo("en-IN");
    private static readonly TimeZoneInfo IndiaTime = FindIndiaTime();
    public const string Empty = "—";

    public static string Number(decimal? value, int decimals = 1) =>
        value is decimal v ? v.ToString("#,##0." + new string('#', decimals), India).TrimEnd('.') : Empty;

    public static string Number(int value) => value.ToString("#,##0", India);

    public static string Kwh(decimal? value, int decimals = 1) =>
        value is null ? Empty : $"{Number(value, decimals)} kWh";

    /// <summary>1319 -> "₹1,319"</summary>
    public static string Money(decimal? value, int decimals = 0) =>
        value is decimal v ? "₹" + v.ToString(decimals == 0 ? "#,##0" : "#,##0.00", India) : Empty;

    public static string Date(DateOnly? value) => value?.ToString("dd MMM yyyy", CultureInfo.InvariantCulture) ?? Empty;

    public static string Date(DateTimeOffset? value) =>
        value is DateTimeOffset v ? ToIndia(v).ToString("dd MMM yyyy", CultureInfo.InvariantCulture) : Empty;

    public static string DateTime(DateTimeOffset? value) =>
        value is DateTimeOffset v ? ToIndia(v).ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture) : Empty;

    /// <summary>2026-10-01 -> "Oct 2026"</summary>
    public static string Month(DateOnly value) => value.ToString("MMM yyyy", CultureInfo.InvariantCulture);

    public static DateTimeOffset ToIndia(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, IndiaTime);

    private static TimeZoneInfo FindIndiaTime()
    {
        foreach (string id in new[] { "Asia/Kolkata", "India Standard Time" })
        {
            if (TimeZoneInfo.TryFindSystemTimeZoneById(id, out TimeZoneInfo? zone)) return zone;
        }
        return TimeZoneInfo.CreateCustomTimeZone("IST", TimeSpan.FromHours(5.5), "IST", "IST");
    }
}
