using Mdms.Contracts.Notifications;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Ui;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.ViewComponents;

public sealed record NotificationBellViewModel(int Unread, IReadOnlyList<NotificationDto> Latest, string AlertsPath, bool Failed);

/// <summary>
/// The header bell: the real unread count and the newest notifications, from the API.
/// If the API is down the header still draws (without a count), so every page keeps working.
/// </summary>
public sealed class NotificationBellViewComponent(NotificationsApiClient notifications) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var user = HttpContext.User;
        string alertsPath = Menu.AlertsPath(user.Role());
        try
        {
            int me = user.Id();
            var unreadTask = notifications.UnreadCountAsync(me, HttpContext.RequestAborted);
            var latestTask = notifications.ListAsync(new NotificationListQuery { UserId = me, PageSize = 6 }, HttpContext.RequestAborted);
            await Task.WhenAll(unreadTask, latestTask);
            return View(new NotificationBellViewModel(unreadTask.Result, latestTask.Result.Items, alertsPath, false));
        }
        catch (ApiException)
        {
            return View(new NotificationBellViewModel(0, [], alertsPath, true));
        }
    }
}
