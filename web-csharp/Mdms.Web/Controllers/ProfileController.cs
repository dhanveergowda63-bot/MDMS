using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.ViewModels.Profile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>
/// Profile & Settings: one page for all three roles, with the signed-in user's sidebar.
/// The open tab lives in the address (/profile?tab=security).
/// The API has no save endpoints yet, so the forms validate and say so.
/// </summary>
[Authorize]
[Route("profile")]
public sealed class ProfileController(SettingsApiClient settings, UsersApiClient users) : Controller
{
    private static readonly string[] Tabs = ["profile", "security", "notifications"];

    [HttpGet("")]
    public async Task<IActionResult> Index(string? tab, CancellationToken ct) =>
        View(await BuildAsync(tab, null, null, null, ct));

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile([Bind(Prefix = "Profile")] ProfileForm form, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("Index", await BuildAsync("profile", form, null, null, ct));
        return NotSavedYet("profile", "Profile details are valid.");
    }

    [HttpPost("security")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSecurity([Bind(Prefix = "Security")] SecurityForm form, CancellationToken ct)
    {
        // Never send passwords back to the browser.
        if (!ModelState.IsValid) return View("Index", await BuildAsync("security", null, new SecurityForm(), null, ct));
        return NotSavedYet("security", "The new password is valid. Changing it needs the API's login endpoints.");
    }

    [HttpPost("notifications")]
    [ValidateAntiForgeryToken]
    public IActionResult SaveNotifications([Bind(Prefix = "Notifications")] NotificationsForm form) =>
        NotSavedYet("notifications", "Notification preferences are noted.");

    private IActionResult NotSavedYet(string tab, string message)
    {
        TempData["Toast"] = $"{message} Saving will work once the API's save endpoint is added.";
        TempData["ToastTone"] = "info";
        return RedirectToAction(nameof(Index), new { tab });
    }

    private async Task<ProfilePageViewModel> BuildAsync(string? tab, ProfileForm? profile, SecurityForm? security,
        NotificationsForm? notifications, CancellationToken ct)
    {
        var account = await users.GetAsync(User.Id(), ct);
        // Users have no saved preferences in the API yet, so the toggles start from the Enterprise defaults.
        var defaults = (await settings.EnterpriseAsync(ct)).NotificationDefaults;
        return new ProfilePageViewModel
        {
            Account = account,
            Tab = tab is not null && Tabs.Contains(tab) ? tab : "profile",
            Profile = profile ?? new ProfileForm { Name = account.Name, Email = account.Email, Phone = account.Phone },
            Security = security ?? new SecurityForm(),
            Notifications = notifications ?? new NotificationsForm { Email = defaults.Email, Sms = defaults.Sms },
        };
    }
}
