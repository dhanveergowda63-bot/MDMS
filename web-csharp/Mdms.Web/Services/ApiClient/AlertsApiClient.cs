using Mdms.Contracts.Alerts;
using Mdms.Contracts.Common;

namespace Mdms.Web.Services.ApiClient;

/// <summary>Reads alerts and submits lifecycle changes through the alert API.</summary>
public sealed class AlertsApiClient(HttpClient http, ILogger<AlertsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<AlertDto>> ListAsync(AlertListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<AlertDto>>("api/v1/alerts", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("zoneId", q.ZoneId).Add("severity", q.Severity).Add("status", q.Status).Add("type", q.Type)
            .Add("unresolved", q.Unresolved).Add("search", q.Search).Add("sort", q.Sort), ct);

    public Task<AlertDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<AlertDto>($"api/v1/alerts/{id}", null, ct);

    public Task<AlertAcknowledgementDto> AcknowledgeAsync(int id, AcknowledgeAlertRequest request, CancellationToken ct) =>
        PostAsync<AlertAcknowledgementDto>($"api/v1/alerts/{id}/acknowledge", request, ct);

    public Task<AlertAcknowledgementDto> ResolveAsync(int id, ResolveAlertRequest request, CancellationToken ct) =>
        PostAsync<AlertAcknowledgementDto>($"api/v1/alerts/{id}/resolve", request, ct);

    public async Task<int> CountAsync(int? zoneId = null, string? severity = null, bool? unresolved = null, CancellationToken ct = default) =>
        (await ListAsync(new AlertListQuery { PageSize = 1, ZoneId = zoneId, Severity = severity, Unresolved = unresolved }, ct)).TotalCount;

    public Task<IReadOnlyList<AlertDto>> OpenCriticalAsync(CancellationToken ct) =>
        ReadAllAsync(page => ListAsync(new AlertListQuery
        {
            Severity = "Critical", Unresolved = true, Page = page, PageSize = 100
        }, ct), ct);

    public Task<IReadOnlyList<AlertDto>> UnresolvedForZoneAsync(int zoneId, CancellationToken ct) =>
        ReadAllAsync(page => ListAsync(new AlertListQuery
        {
            ZoneId = zoneId, Unresolved = true, Sort = "id", Page = page, PageSize = 100
        }, ct), ct);
}
