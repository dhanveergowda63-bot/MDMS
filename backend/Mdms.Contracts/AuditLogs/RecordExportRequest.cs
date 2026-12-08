using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.AuditLogs;

/// <summary>A CSV or PDF file a frontend has just created for the caller.</summary>
public sealed class RecordExportRequest
{
    [Required]
    [AllowedValues("Csv", "Pdf")]
    public string Format { get; init; } = string.Empty;

    [Required]
    [AllowedValues(ExportResources.AuditLogs, ExportResources.Meters, ExportResources.Users,
        ExportResources.Report, ExportResources.Bill, ExportResources.Receipt)]
    public string Resource { get; init; } = string.Empty;

    // Bill, payment or zone id when the file is about one record.
    [StringLength(64)]
    public string? ResourceId { get; init; }
}

/// <summary>What can be exported. The API checks the caller's role per resource.</summary>
public static class ExportResources
{
    public const string AuditLogs = "AuditLogs";
    public const string Meters = "Meters";
    public const string Users = "Users";
    public const string Report = "Report";
    public const string Bill = "Bill";
    public const string Receipt = "Receipt";
}