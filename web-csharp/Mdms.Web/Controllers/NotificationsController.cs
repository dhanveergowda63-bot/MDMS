using Mdms.Contracts.Notifications;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.ViewModels.Notifications;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>
/// Notifications: one page for all three roles (/notifications, /notifications?show=unread).
/// The API takes the user from the token, so everyone only ever sees and changes their own.
/// Actions are POST forms that redirect back (Post/Redirect/Get), so the header bell
/// and the Unread tab always show the new unread count.
/// </summary>
[Authorize]
[Route("notifications")]
public sealed class NotificationsController(NotificationsApiClient notifications) : Controller
{
    private const int PageSize = 10;

    [HttpGet("")]
    public async Task<IActionResult> Index(int page = 1, string? show = null, CancellationToken ct = default)
    {
        int me = User.Id();
        bool unreadOnly = show == "unread";
        page = Math.Clamp(page, 1, 10_000);

        var listTask = notifications.ListAsync(
            new NotificationListQuery { UserId = me, Unread = unreadOnly ? true : null, Page = page, PageSize = PageSize }, ct);
        var unreadTask = notifications.UnreadCountAsync(me, ct);
        await Task.WhenAll(listTask, unreadTask);
        var list = listTask.Result;

        // After marking the last items of the final Unread page as read, that page is empty: go back one.
        int lastPage = Math.Max(1, (int)Math.Ceiling(list.TotalCount / (double)PageSize));
        if (page > lastPage)
        {
            return Redirect(NotificationsPageViewModel.NotificationsUrl(unreadOnly, lastPage));
        }

        return View(new NotificationsPageViewModel(list, unreadOnly, unreadTask.Result));
    }

    [HttpPost("{id:int:min(1)}/read")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkRead(int id, string? returnUrl, CancellationToken ct)
    {
        try
        {
            await notifications.MarkReadAsync(id, ct);
            Toast("Notification marked as read.");
        }
        catch (ApiNotFoundException)
        {
            Toast("That notification no longer exists.", "error");
        }
        return Back(returnUrl);
    }

    [HttpPost("read-all")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead(string? returnUrl, CancellationToken ct)
    {
        var result = await notifications.MarkAllReadAsync(User.Id(), ct);
        Toast(result.Updated switch
        {
            0 => "You have no unread notifications.",
            1 => "1 notification marked as read.",
            int n => $"{n} notifications marked as read.",
        }, result.Updated == 0 ? "info" : "success");
        return Back(returnUrl);
    }

    private void Toast(string message, string tone = "success")
    {
        TempData["Toast"] = message;
        TempData["ToastTone"] = tone;
    }

    /// <summary>Back to the page the form was on; only local addresses (no open redirect).</summary>
    private IActionResult Back(string? returnUrl) =>
        Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToAction(nameof(Index));
}
