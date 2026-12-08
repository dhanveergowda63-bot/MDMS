using Mdms.Contracts.AuditLogs;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.AuditLogs;

/// <summary>The frontends build CSV and PDF files themselves and report each download here.</summary>
[ApiController]
[Produces("application/json")]
[Route("api/v1/audit-logs/exports")]
public sealed class AuditExportsController(AuditWriter audit, MdmsDbContext db, ICurrentUser user) : ControllerBase
{
    [HttpPost]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> Record(RecordExportRequest request, CancellationToken ct)
    {
        bool allowed = Allowed(request.Resource, user.Role);
        // e.g. "Export audit logs (CSV)"; a refused attempt is kept as Failed.
        audit.Add($"Export {Label(request.Resource)} ({request.Format.ToUpperInvariant()})", request.Resource,
            request.ResourceId, user.ZoneId, allowed ? AuditStatus.Success : AuditStatus.Failed);
        await db.SaveChangesAsync(ct);
        return allowed ? NoContent() : Forbid();
    }

    private static bool Allowed(string resource, string role) => resource switch
    {
        ExportResources.AuditLogs => role == Roles.Enterprise,
        ExportResources.Meters or ExportResources.Users or ExportResources.Report => role is Roles.Enterprise or Roles.ZoneAdmin,
        ExportResources.Bill or ExportResources.Receipt => role == Roles.Customer,
        _ => false,
    };

    private static string Label(string resource) => resource switch
    {
        ExportResources.AuditLogs => "audit logs",
        ExportResources.Meters => "meters",
        ExportResources.Users => "users",
        ExportResources.Report => "report",
        ExportResources.Bill => "bill",
        _ => "receipt",
    };
}