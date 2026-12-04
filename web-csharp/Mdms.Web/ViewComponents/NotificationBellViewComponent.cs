using Mdms.Contracts.Notifications;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.ViewComponents;

/// <param name="ReturnUrl">Where "Mark all as read" comes back to: this page, or /notifications after a POST.</param>
public sealed record NotificationBellViewModel(int Unread, IReadOnlyList<NotificationDto> Latest, string ReturnUrl, bool Failed);

/// <summary>
/// The header bell: the real unread count and the newest notifications, from the API.
/// If the API is down the header still draws (without a count), so every page keeps working.
/// </summary>
public sealed class NotificationBellViewComponent(NotificationsApiClient notifications) : ViewComponent
{
    public async Task<IViewComponentResult> InvokeAsync()
    {
        var request = HttpContext.Request;
        // A page drawn by a POST (a form with errors) cannot be reloaded with GET.
        string returnUrl = HttpMethods.IsGet(request.Method) ? request.Path + request.QueryString : "/notifications";
        try
        {
            int me = HttpContext.User.Id();
            var unreadTask = notifications.UnreadCountAsync(me, HttpContext.RequestAborted);
            var latestTask = notifications.ListAsync(new NotificationListQuery { UserId = me, PageSize = 6 }, HttpContext.RequestAborted);
            await Task.WhenAll(unreadTask, latestTask);
            return View(new NotificationBellViewModel(unreadTask.Result, latestTask.Result.Items, returnUrl, false));
        }
        catch (ApiException)
        {
            return View(new NotificationBellViewModel(0, [], returnUrl, true));
        }
    }
}
