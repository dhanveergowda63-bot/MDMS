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
[Authorize]
public sealed class AccountController(AuthApiClient auth, ILogger<AccountController> logger) : Controller
{
    [AllowAnonymous]
    [HttpGet("/")]
    public IActionResult Home() =>
        User.Identity?.IsAuthenticated == true ? Redirect(Roles.HomePath(User.Role())) : RedirectToAction(nameof(Login));

    [AllowAnonymous]
    [HttpGet("/login")]
    public IActionResult Login(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect(Roles.HomePath(User.Role()));
        return View(new LoginViewModel { ReturnUrl = LoginReturnUrl(returnUrl) });
    }

    [AllowAnonymous]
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
        // The cookie lasts as long as the refresh token; ApiSessionRefresher renews the access token inside it.
        await HttpContext.SignInAsync(
            CookieAuthenticationDefaults.AuthenticationScheme,
            CurrentUser.Create(login, DateTimeOffset.UtcNow),
            new AuthenticationProperties { ExpiresUtc = login.RefreshExpiresAt, AllowRefresh = false, IsPersistent = model.RememberMe });
        string? returnUrl = LoginReturnUrl(model.ReturnUrl);
        return returnUrl is null ? Redirect(Roles.HomePath(user.Role)) : LocalRedirect(returnUrl);
    }

    [HttpPost("/logout")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout(CancellationToken ct)
    {
        // End the API session too, so the refresh token from this cookie cannot be used again.
        if (User.ApiSession() is { } api) await auth.LogoutAsync(api.Refresh, ct);
        await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        return RedirectToAction(nameof(Login));
    }

    // Enterprise auto-logout. ApiSessionRefresher has already ended the session when the user gets here.
    [AllowAnonymous]
    [HttpGet("/session-expired")]
    public IActionResult SessionExpired(string? returnUrl)
    {
        if (User.Identity?.IsAuthenticated == true) return Redirect(Roles.HomePath(User.Role()));
        return View(model: Url.Action(nameof(Login), new { returnUrl = LoginReturnUrl(returnUrl) }));
    }

    private string? LoginReturnUrl(string? returnUrl)
    {
        if (!Url.IsLocalUrl(returnUrl)) return null;
        // A session opened before the redirect fix can still carry the POST-only logout URL.
        string path = Url.Content(returnUrl).Split('?', '#')[0].TrimEnd('/');
        return path.Equals(Url.Action(nameof(Logout)), StringComparison.OrdinalIgnoreCase) ? null : returnUrl;
    }

    // Activity on a page that sends no requests (a long form): mdms.js calls this, so the server
    // sees the user as active. ApiSessionRefresher does the work; this only answers.
    [HttpGet("/session/ping")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public IActionResult Ping() => NoContent();

    [AllowAnonymous]
    [HttpGet("/forgot-password")]
    public IActionResult ForgotPassword() => View(new ForgotPasswordViewModel());


    [AllowAnonymous]
    [HttpGet("/check-email")]
    public IActionResult CheckEmail(string? email) => View(model: email ?? "your email");

    [AllowAnonymous]
    [HttpPost("/forgot-password")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ForgotPassword(ForgotPasswordViewModel model, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View(model);
        try
        {
            await auth.RequestResetAsync(model.Email.Trim(), ct);
        }
        catch (ApiRateLimitedException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
        catch (ApiException ex) when (ex.StatusCode == 503)
        {
            ModelState.AddModelError(string.Empty, "Password reset email is not available right now. Please try again later.");
            return View(model);
        }
        // The next screen looks the same whether or not the email exists.
        return RedirectToAction(nameof(CheckEmail), new { email = model.Email.Trim() });
    }

    [AllowAnonymous]
    [HttpGet("/reset-password/{token}")]
    public async Task<IActionResult> ResetPassword(string token, CancellationToken ct)
    {
        string status = await auth.CheckResetLinkAsync(token, ct);
        if (status != "valid") return View("ResetLinkProblem", LinkMessage(status));
        return View(new ResetPasswordViewModel { Token = token });
    }

    [AllowAnonymous]
    [HttpPost("/reset-password/{token}")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ResetPassword(string token, ResetPasswordViewModel model, CancellationToken ct)
    {
        model.Token = token;
        if (!ModelState.IsValid) return View(model);
        try
        {
            await auth.ResetPasswordAsync(token, model.Password, ct);
            return RedirectToAction(nameof(PasswordUpdated));
        }
        catch (ApiValidationException ex) when (ex.Errors.ContainsKey("Token"))
        {
            // The link expired or was used while the form was open.
            return View("ResetLinkProblem", ex.Errors["Token"].FirstOrDefault() ?? LinkMessage("invalid"));
        }
        catch (ApiValidationException ex)
        {
            foreach (string message in ex.Errors.Values.SelectMany(m => m)) ModelState.AddModelError(nameof(model.Password), message);
            return View(model);
        }
        catch (ApiRateLimitedException ex)
        {
            ModelState.AddModelError(string.Empty, ex.Message);
            return View(model);
        }
    }

    private static string LinkMessage(string status) => status switch
    {
        "expired" => "This reset link has expired. Please request a new one.",
        "used" => "This reset link has already been used. Please request a new one.",
        _ => "This reset link is not valid. Please request a new one.",
    };

    [AllowAnonymous]
    [HttpGet("/password-updated")]
    public IActionResult PasswordUpdated() => View();
}
