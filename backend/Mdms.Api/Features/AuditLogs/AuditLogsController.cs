using Mdms.Contracts.Common;
using Mdms.Contracts.AuditLogs;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using Mdms.Security.Authorization;

namespace Mdms.Api.Features.AuditLogs;

[ApiController]
[Authorize(Policy = Policies.Enterprise)]
[Produces("application/json")]
[Route("api/v1/audit-logs")]
public sealed class AuditLogsController(AuditLogQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<AuditLogDto>>> List([FromQuery] AuditLogListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<AuditLogDto>> Get(int id, CancellationToken ct)
    {
        var auditLog = await queries.GetAsync(id, ct);
        return auditLog is null ? NotFound() : auditLog;
    }
}