using Mdms.Contracts.Bills;
using Mdms.Contracts.Common;

namespace Mdms.Web.Services.ApiClient;

/// <summary>/api/v1/bills: lists and details, and for the enterprise admin billing (summary, generate, due-date check).</summary>
public sealed class BillsApiClient(HttpClient http, ILogger<BillsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<BillMonthSummaryDto> SummaryAsync(int year, int month, CancellationToken ct = default) =>
        GetAsync<BillMonthSummaryDto>("api/v1/bills/summary", new QueryParams().Add("year", year).Add("month", month), ct);

    public Task<GenerateBillsResult> GenerateAsync(int year, int month, CancellationToken ct = default) =>
        PostAsync<GenerateBillsResult>("api/v1/bills/generate", new GenerateBillsRequest { Year = year, Month = month }, ct);

    public Task<ProcessDueBillsResult> ProcessDueAsync(CancellationToken ct = default) =>
        PostAsync<ProcessDueBillsResult>("api/v1/bills/process-due", new { }, ct);

    public Task<PagedResult<BillDto>> ListAsync(BillListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<BillDto>>("api/v1/bills", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("customerId", q.CustomerId).Add("status", q.Status).Add("sort", q.Sort), ct);

    /// <summary>One bill with a row for every day of its month.</summary>
    public Task<BillDetailsDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<BillDetailsDto>($"api/v1/bills/{id}", null, ct);
}
