using Mdms.Contracts.Users;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.ViewModels.Profile;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>
/// Profile & Settings: one page for all three roles, with the signed-in user's sidebar.
/// The open tab lives in the address (/profile?tab=security).
/// Profile details and notification preferences are saved through the API.
/// Changing the password needs the API's login endpoints, which do not exist yet.
/// </summary>
[Authorize]
[Route("profile")]
public sealed class ProfileController(UsersApiClient users) : Controller
{
    private static readonly string[] Tabs = ["profile", "security", "notifications"];

    [HttpGet("")]
    public async Task<IActionResult> Index(string? tab, CancellationToken ct) =>
        View(await BuildAsync(tab, null, null, null, ct));

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile([Bind(Prefix = "Profile")] ProfileForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                // Always the signed-in user's own account, never an id from the form.
                UserDto saved = await users.SaveProfileAsync(User.Id(),
                    new UpdateProfileRequest { Name = form.Name, Email = form.Email, Phone = form.Phone }, ct);

                // Refresh the sign-in cookie, so the header shows the new name and email at once.
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                    CurrentUser.Create(saved.Id, saved.Name, saved.Email, saved.Role, saved.ZoneId));
                TempData["Toast"] = "Profile saved.";
                return RedirectToAction(nameof(Index), new { tab = "profile" });
            }
            catch (ApiConflictException ex)
            {
                ModelState.AddModelError("Profile.Email", ex.Message);
            }
            catch (ApiValidationException ex)
            {
                ModelState.AddApiErrors(ex, "Profile");
            }
        }
        return View("Index", await BuildAsync("profile", form, null, null, ct));
    }

    [HttpPost("security")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSecurity([Bind(Prefix = "Security")] SecurityForm form, CancellationToken ct)
    {
        // Never send passwords back to the browser.
        if (!ModelState.IsValid) return View("Index", await BuildAsync("security", null, new SecurityForm(), null, ct));
        TempData["Toast"] = "The new password is valid. Changing it needs the API's login endpoints, which are not built yet.";
        TempData["ToastTone"] = "info";
        return RedirectToAction(nameof(Index), new { tab = "security" });
    }

    [HttpPost("notifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotifications([Bind(Prefix = "Notifications")] NotificationsForm form, CancellationToken ct)
    {
        await users.SavePreferencesAsync(User.Id(), new NotificationPreferencesDto { Email = form.Email, Sms = form.Sms }, ct);
        TempData["Toast"] = "Notification preferences saved.";
        return RedirectToAction(nameof(Index), new { tab = "notifications" });
    }

    private async Task<ProfilePageViewModel> BuildAsync(string? tab, ProfileForm? profile, SecurityForm? security,
        NotificationsForm? notifications, CancellationToken ct)
    {
        int me = User.Id();
        var accountTask = users.GetAsync(me, ct);
        var prefsTask = users.PreferencesAsync(me, ct); // saved choices, or the Enterprise defaults
        await Task.WhenAll(accountTask, prefsTask);
        var account = accountTask.Result;

        return new ProfilePageViewModel
        {
            Account = account,
            Tab = tab is not null && Tabs.Contains(tab) ? tab : "profile",
            Profile = profile ?? new ProfileForm { Name = account.Name, Email = account.Email, Phone = account.Phone },
            Security = security ?? new SecurityForm(),
            Notifications = notifications ?? new NotificationsForm { Email = prefsTask.Result.Email, Sms = prefsTask.Result.Sms },
        };
    }
}
