using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;

namespace Mdms.Web.Services.ApiClient;

/// <summary>GET /api/v1/notifications</summary>
public sealed class NotificationsApiClient(HttpClient http, ILogger<NotificationsApiClient> logger) : ApiClientBase(http, logger)
{
    public Task<PagedResult<NotificationDto>> ListAsync(NotificationListQuery q, CancellationToken ct = default) =>
        GetAsync<PagedResult<NotificationDto>>("api/v1/notifications", new QueryParams()
            .Add("page", q.Page).Add("pageSize", q.PageSize)
            .Add("userId", q.UserId).Add("unread", q.Unread), ct);

    /// <summary>Counted by the API; nothing else is downloaded.</summary>
    public async Task<int> UnreadCountAsync(int userId, CancellationToken ct = default) =>
        (await ListAsync(new NotificationListQuery { UserId = userId, Unread = true, PageSize = 1 }, ct)).TotalCount;

    public Task MarkReadAsync(int id, CancellationToken ct) =>
        PostAsync($"api/v1/notifications/{id}/read", new { }, ct);

    public Task<UpdatedCount> MarkAllReadAsync(int userId, CancellationToken ct) =>
        PostAsync<UpdatedCount>($"api/v1/notifications/read-all?userId={userId}", new { }, ct);
}
