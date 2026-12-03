using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/meters</summary>
public sealed class MetersApiClient(HttpClient http, ILogger<MetersApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<MeterDto>> ListAsync(MeterListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<MeterDto>>("api/v1/meters", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("zoneId", q.ZoneId).Add("ownerId", q.OwnerId)
            .Add("status", q.Status).Add("tariffCategory", q.TariffCategory)
            .Add("search", q.Search).Add("sort", q.Sort), ct);

    public Task<MeterDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<MeterDto>($"api/v1/meters/{id}", null, ct);

    /// <summary>How many meters match, counted by the API (one row downloaded).</summary>
    public async Task<int> CountAsync(int? zoneId = null, string? status = null, CancellationToken ct = default) =>
        (await ListAsync(new MeterListQuery { PageSize = 1, ZoneId = zoneId, Status = status }, ct)).TotalCount;
}
