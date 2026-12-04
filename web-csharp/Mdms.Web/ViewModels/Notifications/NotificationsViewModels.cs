using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;

namespace Mdms.Web.ViewModels.Notifications;

/// <summary>The Notifications page: one page of the list, the open tab and the unread total.</summary>
public sealed record NotificationsPageViewModel(PagedResult<NotificationDto> Notifications, bool UnreadOnly, int UnreadCount)
{
    /// <summary>The page's own address, so each form comes back to the same tab and page.</summary>
    public string CurrentUrl => NotificationsUrl(UnreadOnly, Notifications.Page);

    public static string NotificationsUrl(bool unreadOnly, int page)
    {
        var query = new List<string>();
        if (unreadOnly) query.Add("show=unread");
        if (page > 1) query.Add($"page={page}");
        return query.Count == 0 ? "/notifications" : "/notifications?" + string.Join("&", query);
    }
}
