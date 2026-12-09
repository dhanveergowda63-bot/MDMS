namespace Mdms.Web.Ui;

/// <summary>The measured value and threshold of an automatic alert, with the unit of its rule.</summary>
public static class AlertValues
{
    public static string Text(string type, decimal? value) => value is not { } v ? "—" : type switch
    {
        "High consumption" or "Low consumption" => Format.Kwh(v, 2),
        "Abnormal reading" => $"{Format.Number(v, 0)} events",
        "Inactive meter" => $"{Format.Number(v, 0)} h",
        _ => Format.Number(v, 2),
    };
}
