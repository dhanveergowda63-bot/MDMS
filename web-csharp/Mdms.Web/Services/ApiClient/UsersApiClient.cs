using Mdms.Contracts.Common;
using Mdms.Contracts.Users;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/users</summary>
public sealed class UsersApiClient(HttpClient http, ILogger<UsersApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<UserDto>> ListAsync(UserListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<UserDto>>("api/v1/users", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("zoneId", q.ZoneId).Add("role", q.Role).Add("status", q.Status)
            .Add("search", q.Search).Add("sort", q.Sort), ct);

    public Task<UserDto> GetAsync(int id, CancellationToken ct = default) =>
        GetAsync<UserDto>($"api/v1/users/{id}", null, ct);

    /// <summary>Active and deactivated users at the end of a year.</summary>
    public Task<UserStatsDto> StatsAsync(int year, CancellationToken ct = default) =>
        GetAsync<UserStatsDto>("api/v1/users/stats", new QueryParams().Add("year", year), ct);

    public async Task<int> CountAsync(int? zoneId = null, string? role = null, string? status = null, CancellationToken ct = default) =>
        (await ListAsync(new UserListQuery { PageSize = 1, ZoneId = zoneId, Role = role, Status = status }, ct)).TotalCount;

    public Task<UserDto> CreateAsync(CreateCustomerRequest request, CancellationToken ct) =>
        PostAsync<UserDto>("api/v1/users", request, ct);

    public Task<UserDto> UpdateAsync(int id, UpdateUserRequest request, CancellationToken ct) =>
        PutAsync<UserDto>($"api/v1/users/{id}", request, ct);

    public Task<UpdatedCount> SetStatusAsync(List<int> ids, string status, CancellationToken ct) =>
        PostAsync<UpdatedCount>("api/v1/users/status", new ChangeCustomerStatusRequest { UserIds = ids, Status = status }, ct);

    public Task<IReadOnlyList<UserDto>> AllAsync(int? zoneId, string? role, string? status, CancellationToken ct,
        string? search = null, string sort = "name") =>
        ReadAllAsync(page => ListAsync(new UserListQuery
        {
            ZoneId = zoneId, Role = role, Status = status, Search = search, Sort = sort, Page = page, PageSize = 100
        }, ct), ct);
}
