using Mdms.Contracts.Common;
using Mdms.Contracts.Consumption;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Readings;
using System.Text.Json;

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

    public Task<MeterDto> CreateAsync(CreateMeterRequest request, CancellationToken ct) =>
        PostAsync<MeterDto>("api/v1/meters", request, ct);

    public Task<MeterDto> UpdateAsync(int id, UpdateMeterRequest request, CancellationToken ct) =>
        PutAsync<MeterDto>($"api/v1/meters/{id}", request, ct);

    public Task<UpdatedCount> SetStatusAsync(List<int> ids, string status, CancellationToken ct) =>
        PostAsync<UpdatedCount>("api/v1/meters/status", new ChangeMeterStatusRequest { MeterIds = ids, Status = status }, ct);

    public Task<IReadOnlyList<Mdms.Contracts.Readings.DailyReadingDto>> ReadingsAsync(int id, DateOnly from, DateOnly to,
        CancellationToken ct, DateTimeOffset? through = null) =>
        GetAsync<IReadOnlyList<Mdms.Contracts.Readings.DailyReadingDto>>(
            $"api/v1/meters/{id}/readings", new QueryParams().Add("from", from).Add("to", to)
                .Add("through", through?.ToString("O", System.Globalization.CultureInfo.InvariantCulture)), ct);

    public Task<IReadOnlyList<Mdms.Contracts.Readings.HourlyReadingDto>> HourlyAsync(int id, DateOnly date,
        CancellationToken ct, DateTimeOffset? through = null) =>
        GetAsync<IReadOnlyList<Mdms.Contracts.Readings.HourlyReadingDto>>(
            $"api/v1/meters/{id}/readings/hourly", new QueryParams().Add("date", date).Add("aggregate", "true")
                .Add("through", through?.ToString("O", System.Globalization.CultureInfo.InvariantCulture)), ct);

    public Task<JsonElement> LatestReadingsAsync(int id, LatestReadingsQuery query, CancellationToken ct)
    {
        string parameters = new QueryParams().Add("limit", query.Limit).ToQueryString();
        if (query.Cursor is { } cursor) parameters += "&cursor=" + Uri.EscapeDataString(cursor);
        // Keep the API's cursor string intact across the MVC hop.
        return GetAsync<JsonElement>($"api/v1/meters/{id}/readings/latest{parameters}", null, ct);
    }

    public Task<IReadOnlyList<MeterDto>> AllAsync(int? zoneId, int? ownerId, string? status, string? tariff, string? search, string sort, CancellationToken ct) =>
        ReadAllAsync(page => ListAsync(new MeterListQuery
        {
            ZoneId = zoneId, OwnerId = ownerId, Status = status, TariffCategory = tariff, Search = search,
            Sort = sort, Page = page, PageSize = 100
        }, ct), ct);

    public async Task<DateOnly?> LatestDayAsync(int? zoneId, CancellationToken ct) =>
        (await ListAsync(new MeterListQuery { ZoneId = zoneId, Sort = "-lastReadingAt", PageSize = 1 }, ct))
            .Items.FirstOrDefault()?.LastReadingAt is DateTimeOffset last
            ? DateOnly.FromDateTime(last.ToOffset(TimeSpan.FromMinutes(330)).DateTime) : null;

    /// <summary>One meter's cumulative consumption today; the API answers 404 outside the caller's scope.</summary>
    public Task<TodayConsumptionDto> TodayConsumptionAsync(int meterId, CancellationToken ct) =>
        GetAsync<TodayConsumptionDto>($"api/v1/meters/{meterId}/consumption/today", null, ct);
}
