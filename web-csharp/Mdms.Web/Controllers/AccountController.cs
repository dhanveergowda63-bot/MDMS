using Mdms.Contracts.Auth;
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
/// Login checks the email and password with POST /api/v1/auth/login and keeps the
/// returned token in the encrypted sign-in cookie; every API call then sends it.
/// </summary>
[AllowAnonymous]
public sealed class AccountController(AuthApiClient auth, ILogger<AccountController> logger) : Controller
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

        LoginResponse? login;
        try
        {
            login = await auth.LoginAsync(model.Email.Trim(), model.Password, ct);
        }
        catch (ApiRateLimitedException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }

        if (login is null)
        {
            // The API gives one answer for unknown email, wrong password, locked or deactivated
            // account, so we never reveal which emails exist.
            logger.LogInformation("Sign-in refused by the API");
            ModelState.AddModelError(string.Empty, "Email or password is incorrect, or the account is locked or deactivated.");
            return View(model);
        }

        LoginUserDto user = login.User;
        // The cookie ends when the token does, so the site never holds an expired token for long.
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            CurrentUser.Create(user.Id, user.Name, user.Email, user.Role, user.ZoneId, login.Token),
            new AuthenticationProperties { ExpiresUtc = login.ExpiresAt, AllowRefresh = false });
        return Url.IsLocalUrl(model.ReturnUrl) ? LocalRedirect(model.ReturnUrl) : Redirect(Roles.HomePath(user.Role));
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
}
