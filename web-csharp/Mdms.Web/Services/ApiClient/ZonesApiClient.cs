using Mdms.Contracts.Common;
using Mdms.Contracts.Zones;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/zones</summary>
public sealed class ZonesApiClient(HttpClient http, ILogger<ZonesApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<ZoneDto>> ListAsync(ZoneListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<ZoneDto>>("api/v1/zones", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("search", q.Search).Add("status", q.Status).Add("sort", q.Sort), ct);

    public Task<ZoneDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<ZoneDto>($"api/v1/zones/{id}", null, ct);

    /// <summary>Every zone (there are only a few), for dropdowns and comparisons.</summary>
    public async Task<IReadOnlyList<ZoneDto>> AllAsync(CancellationToken ct = default) =>
        (await ListAsync(new ZoneListQuery { PageSize = 100, Sort = "name" }, ct)).Items;
}
