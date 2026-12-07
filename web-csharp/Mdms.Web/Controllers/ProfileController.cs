using Mdms.Contracts.Profile;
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
/// Everything goes through /api/v1/me, so the API always uses the id inside the token.
/// </summary>
[Authorize]
[Route("profile")]
public sealed class ProfileController(ProfileApiClient me) : Controller
{
    private static readonly string[] Tabs = ["profile", "security", "notifications"];

    [HttpGet("")]
    public async Task<IActionResult> Index(string? tab, CancellationToken ct) =>
        View(await BuildAsync(tab, null, null, ct));

    [HttpPost("profile")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveProfile([Bind(Prefix = "Profile")] ProfileForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                UserDto saved = await me.SaveAsync(new UpdateProfileRequest { Name = form.Name, Phone = form.Phone }, ct);

                // Refresh the sign-in cookie (same token), so the header shows the new name at once.
                var auth = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
                await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme,
                    CurrentUser.Create(saved.Id, saved.Name, saved.Email, saved.Role, saved.ZoneId,
                        User.ApiSession() ?? throw new InvalidOperationException("Signed in without an API session.")),
                    auth.Properties);
                TempData["Toast"] = "Profile saved.";
                return RedirectToAction(nameof(Index), new { tab = "profile" });
            }
            catch (ApiValidationException ex)
            {
                ModelState.AddApiErrors(ex, "Profile");
            }
        }
        return View("Index", await BuildAsync("profile", form, null, ct));
    }

    [HttpPost("security")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSecurity([Bind(Prefix = "Security")] SecurityForm form, CancellationToken ct)
    {
        if (ModelState.IsValid)
        {
            try
            {
                await me.ChangePasswordAsync(new ChangePasswordRequest { CurrentPassword = form.Current, NewPassword = form.Password }, ct);
                TempData["Toast"] = "Password updated.";
                return RedirectToAction(nameof(Index), new { tab = "security" });
            }
            catch (ApiValidationException ex)
            {
                // The API names the fields CurrentPassword / NewPassword; the form calls them Current / Password.
                foreach ((string key, string[] messages) in ex.Errors)
                {
                    string field = key.Contains("current", StringComparison.OrdinalIgnoreCase) ? "Security.Current"
                        : key.Contains("new", StringComparison.OrdinalIgnoreCase) ? "Security.Password"
                        : string.Empty;
                    foreach (string message in messages) ModelState.AddModelError(field, message);
                }
                if (ex.Errors.Count == 0) ModelState.AddModelError(string.Empty, "The password could not be changed.");
            }
            catch (ApiRateLimitedException ex)
            {
                ModelState.AddModelError(string.Empty, ex.Message);
            }
        }
        // Never send passwords back to the browser.
        return View("Index", await BuildAsync("security", null, null, ct));
    }

    [HttpPost("notifications")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveNotifications([Bind(Prefix = "Notifications")] NotificationsForm form, CancellationToken ct)
    {
        await me.SavePreferencesAsync(new NotificationPreferencesDto { Email = form.Email, Sms = form.Sms }, ct);
        TempData["Toast"] = "Notification preferences saved.";
        return RedirectToAction(nameof(Index), new { tab = "notifications" });
    }

    private async Task<ProfilePageViewModel> BuildAsync(string? tab, ProfileForm? profile, NotificationsForm? notifications, CancellationToken ct)
    {
        var accountTask = me.GetAsync(ct);
        var prefsTask = me.PreferencesAsync(ct); // saved choices, or the Enterprise defaults
        await Task.WhenAll(accountTask, prefsTask);
        var account = accountTask.Result;

        return new ProfilePageViewModel
        {
            Account = account,
            Tab = tab is not null && Tabs.Contains(tab) ? tab : "profile",
            Profile = profile ?? new ProfileForm { Name = account.Name, Phone = account.Phone ?? "" },
            Security = new SecurityForm(),
            Notifications = notifications ?? new NotificationsForm { Email = prefsTask.Result.Email, Sms = prefsTask.Result.Sms },
        };
    }
}
