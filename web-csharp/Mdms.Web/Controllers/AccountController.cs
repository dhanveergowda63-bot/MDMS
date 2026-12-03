using Mdms.Contracts.Users;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.ViewModels.Account;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>
/// Login, logout and the password screens.
/// The API has no login endpoint yet, so sign-in finds the account by email through
/// GET /api/v1/users and does NOT check the password (temporary, like the React demo login).
/// When POST /api/v1/auth/login exists, only <see cref="FindAccountAsync"/> changes.
/// </summary>
[AllowAnonymous]
public sealed class AccountController(UsersApiClient users, IConfiguration config, ILogger<AccountController> logger) : Controller
{
    [HttpGet("/")]
    public IActionResult Home() =>
        User.Identity?.IsAuthenticated == true ? Redirect(Roles.HomePath(User.Role())) : RedirectToAction(nameof(Login));

    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect(Roles.HomePath(User.Role()));
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost("/login")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);

        UserDto? user = await FindAccountAsync(model.Email, ct);
        if (user is null)
        {
            // Same message for an unknown email and a wrong password: never reveal which emails exist.
            ModelState.AddModelError(string.Empty, "Email or password is incorrect.");
            return View(model);
        }
        if (user.Status != "Active")
        {
            ModelState.AddModelError(string.Empty, "This account has been deactivated. Contact your administrator.");
            return View(model);
        }

        await SignInAsync(user);
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : Redirect(Roles.HomePath(user.Role));
    }

    /// <summary>Phase 1 role switcher: one click signs in as the demo account of a role.</summary>
    [HttpPost("/login/demo/{role}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DemoLogin(string role, CancellationToken ct)
    {
        string key = role switch { Roles.Enterprise => "Enterprise", Roles.ZoneAdmin => "ZoneAdmin", _ => "Customer" };
        string? email = config[$"DemoAccounts:{key}"];
        UserDto? user = email is null ? null : await FindAccountAsync(email, ct);
        if (user is null)
        {
            TempData["Toast"] = "The demo account was not found. Is the database seeded?";
            TempData["ToastTone"] = "error";
            return RedirectToAction(nameof(Login));
        }
        await SignInAsync(user);
        return Redirect(Roles.HomePath(user.Role));
    }

    [HttpGet("/logout")]
    public async Task<IActionResult> Logout()
    {
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    [HttpGet("/forgot-password")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    [HttpPost("/forgot-password")]
    [ValidateAntiForgeryToken]
    public IActionResult ForgotPassword(ForgotPasswordViewModel model)
    {
        if (!ModelState.IsValid) return View(model);
        // The reset email is sent by the API (Mdms.Messaging) once its endpoint exists.
        // The next screen looks the same whether or not the email exists.
        return RedirectToAction(nameof(CheckEmail), new { email = model.Email.Trim() });
    }

    [HttpGet("/check-email")]
    public IActionResult CheckEmail(string? email) => View(model: email ?? "your email");

    [HttpGet("/reset-password/{token}")]
    public IActionResult ResetPassword(string token) => View(new ResetPasswordViewModel { Token = token });

    [HttpPost("/reset-password/{token}")]
    [ValidateAntiForgeryToken]
    public IActionResult ResetPassword(string token, ResetPasswordViewModel model)
    {
        model.Token = token;
        if (!ModelState.IsValid) return View(model);
        return RedirectToAction(nameof(PasswordUpdated));
    }

    [HttpGet("/password-updated")]
    public IActionResult PasswordUpdated() => View();

    private async Task<UserDto?> FindAccountAsync(string email, CancellationToken ct)
    {
        UserDto? user = await users.FindByEmailAsync(email, ct);
        if (user is null) logger.LogInformation("Sign-in attempt for an unknown email");
        return user;
    }

    private Task SignInAsync(UserDto user) =>
        HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            CurrentUser.Create(user.Id, user.Name, user.Email, user.Role, user.ZoneId));
}
