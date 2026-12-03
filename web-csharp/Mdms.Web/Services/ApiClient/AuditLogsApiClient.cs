using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Common;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/audit-logs</summary>
public sealed class AuditLogsApiClient(HttpClient http, ILogger<AuditLogsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<AuditLogDto>> ListAsync(AuditLogListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<AuditLogDto>>("api/v1/audit-logs", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("zoneId", q.ZoneId).Add("userId", q.UserId).Add("status", q.Status)
            .Add("from", q.From).Add("to", q.To).Add("search", q.Search).Add("sort", q.Sort), ct);
}
