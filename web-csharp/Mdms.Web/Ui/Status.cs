namespace Mdms.Web.Ui;

/// <summary>The colour of a status badge, chosen from the status word.</summary>
public static class Status
{
    public static string Tone(string? status) => status switch
    {
        "Active" or "Paid" or "Resolved" or "Success" or "Succeeded" or "Completed" => "success",
        "Pending" or "Warning" or "Acknowledged" => "warning",
        "Overdue" or "Critical" or "Failed" or "Deactivated" or "Open" => "danger",
        "Info" or "Queued" or "Processing" or "Running" => "info",
        _ => "neutral",
    };
}
