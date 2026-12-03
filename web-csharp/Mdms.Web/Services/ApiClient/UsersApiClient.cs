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

    /// <summary>Saves name, email and phone. Throws ApiConflictException when the email is taken.</summary>
    public Task<UserDto> SaveProfileAsync(int id, UpdateProfileRequest request, CancellationToken ct = default) =>
        PutAsync<UserDto>($"api/v1/users/{id}/profile", request, ct);

    /// <summary>The user's saved Email/SMS choices, or the Enterprise defaults.</summary>
    public Task<NotificationPreferencesDto> PreferencesAsync(int id, CancellationToken ct = default) =>
        GetAsync<NotificationPreferencesDto>($"api/v1/users/{id}/notification-preferences", null, ct);

    public Task<NotificationPreferencesDto> SavePreferencesAsync(int id, NotificationPreferencesDto prefs, CancellationToken ct = default) =>
        PutAsync<NotificationPreferencesDto>($"api/v1/users/{id}/notification-preferences", prefs, ct);

    /// <summary>Active and deactivated users at the end of a year.</summary>
    public Task<UserStatsDto> StatsAsync(int year, CancellationToken ct = default) =>
        GetAsync<UserStatsDto>("api/v1/users/stats", new QueryParams().Add("year", year), ct);

    public async Task<int> CountAsync(int? zoneId = null, string? role = null, string? status = null, CancellationToken ct = default) =>
        (await ListAsync(new UserListQuery { PageSize = 1, ZoneId = zoneId, Role = role, Status = status }, ct)).TotalCount;

    /// <summary>The user with exactly this email, or null.</summary>
    public async Task<UserDto?> FindByEmailAsync(string email, CancellationToken ct = default)
    {
        string wanted = email.Trim();
        var page = await ListAsync(new UserListQuery { Search = wanted, PageSize = 10 }, ct);
        return page.Items.FirstOrDefault(u => string.Equals(u.Email, wanted, StringComparison.OrdinalIgnoreCase));
    }
}
