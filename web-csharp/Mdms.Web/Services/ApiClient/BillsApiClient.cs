using Mdms.Contracts.Bills;
using Mdms.Contracts.Common;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/bills</summary>
public sealed class BillsApiClient(HttpClient http, ILogger<BillsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<BillDto>> ListAsync(BillListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<BillDto>>("api/v1/bills", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("customerId", q.CustomerId).Add("status", q.Status).Add("sort", q.Sort), ct);

    /// <summary>One bill with a row for every day of its month.</summary>
    public Task<BillDetailsDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<BillDetailsDto>($"api/v1/bills/{id}", null, ct);
}
