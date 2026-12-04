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

    /// <summary>Every zone, for dropdowns, dashboard markers and comparisons.</summary>
    public Task<IReadOnlyList<ZoneDto>> AllAsync(CancellationToken ct = default) =>
        ReadAllAsync(page => ListAsync(new ZoneListQuery { Page = page, PageSize = 100, Sort = "name" }, ct), ct);

    public Task<ZoneDto> CreateAsync(CreateZoneRequest request, CancellationToken ct) =>
        PostAsync<ZoneDto>("api/v1/zones", request, ct);

    public Task<ZoneDto> UpdateAsync(int id, ZoneDetailsRequest request, CancellationToken ct) =>
        PutAsync<ZoneDto>($"api/v1/zones/{id}", request, ct);

    public Task DeleteAsync(int id, CancellationToken ct) => DeleteAsync($"api/v1/zones/{id}", ct);

    public Task<ZoneImpactDto> ImpactAsync(int id, CancellationToken ct) =>
        GetAsync<ZoneImpactDto>($"api/v1/zones/{id}/impact", null, ct);

    public Task<UpdatedCount> SetStatusAsync(List<int> ids, string status, CancellationToken ct) =>
        PostAsync<UpdatedCount>("api/v1/zones/status", new ChangeZoneStatusRequest { ZoneIds = ids, Status = status }, ct);

    public Task<IReadOnlyList<Mdms.Contracts.Consumption.ZoneDailyConsumptionDto>> ConsumptionAsync(int id, DateOnly from, DateOnly to, CancellationToken ct) =>
        GetAsync<IReadOnlyList<Mdms.Contracts.Consumption.ZoneDailyConsumptionDto>>(
            $"api/v1/zones/{id}/consumption", new QueryParams().Add("from", from).Add("to", to), ct);

    /// <summary>GET /api/v1/zones/{id}/consumption/hourly: only hours with readings are returned.</summary>
    public Task<IReadOnlyList<Mdms.Contracts.Consumption.ZoneHourlyConsumptionDto>> HourlyConsumptionAsync(int id, DateOnly date, CancellationToken ct) =>
        GetAsync<IReadOnlyList<Mdms.Contracts.Consumption.ZoneHourlyConsumptionDto>>(
            $"api/v1/zones/{id}/consumption/hourly", new QueryParams().Add("date", date), ct);
}
