using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Common;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/audit-logs, and POST /api/v1/audit-logs/exports for each CSV or PDF this app builds.</summary>
public sealed class AuditLogsApiClient(HttpClient http, ILogger<AuditLogsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<AuditLogDto>> ListAsync(AuditLogListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<AuditLogDto>>("api/v1/audit-logs", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("zoneId", q.ZoneId).Add("userId", q.UserId).Add("status", q.Status)
            .Add("from", q.From).Add("to", q.To).Add("search", q.Search).Add("sort", q.Sort), ct);

    /// <summary>
    /// Records a download in the audit log. Never throws: the file is still sent when the API cannot be reached.
    /// </summary>
    public async Task RecordExportAsync(string format, string resource, string? resourceId, CancellationToken ct = default)
    {
        try
        {
            await PostAsync("api/v1/audit-logs/exports",
                new RecordExportRequest { Format = format, Resource = resource, ResourceId = resourceId }, ct);
        }
        catch (ApiException ex)
        {
            logger.LogWarning(ex, "Could not record the {Format} export of {Resource} in the audit log", format, resource);
        }
    }

    /// <summary>Every entry matching the filters, page by page; stops after <paramref name="limit"/> entries.</summary>
    public async Task<(IReadOnlyList<AuditLogDto> Items, int TotalCount)> AllAsync(AuditLogListQuery filters, int limit, CancellationToken ct)
    {
        var items = new List<AuditLogDto>();
        for (int page = 1; ; page++)
        {
            var result = await ListAsync(new AuditLogListQuery
            {
                Search = filters.Search, Status = filters.Status, From = filters.From, To = filters.To, Sort = filters.Sort,
                ZoneId = filters.ZoneId, UserId = filters.UserId, Page = page, PageSize = 100,
            }, ct);
            items.AddRange(result.Items);
            if (result.Items.Count == 0 || items.Count >= result.TotalCount || items.Count >= limit)
                return (items.Take(limit).ToList(), result.TotalCount);
        }
    }
}
