using System.Collections.Concurrent;
using System.Security.Claims;
using Mdms.Contracts.Auth;
using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Mdms.Web.Infrastructure.Auth;

/// <summary>
/// Runs for every request with the sign-in cookie (CookieAuthenticationEvents.OnValidatePrincipal).
/// - Enterprise auto-logout: no request for IdleMinutes ends the session (also on the API) and the
///   user sees Session expired. mdms.js pings /session/ping while the user works on one page.
/// - When the API access token is about to expire, swaps the refresh token for a new pair.
/// - When the API says the session is over, signs the user out.
/// </summary>
public static class ApiSessionRefresher
{
    // Set on HttpContext.Items when the inactivity limit ended the session; Program.cs then
    // redirects to Session expired instead of Login.
    public const string IdleExpiredItem = "mdms:idle-expired";

    // Swap early: the token must still be valid when the API call arrives.
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(60);

    // How long a finished swap is kept for requests that still carry the old cookie.
    private static readonly TimeSpan ShareFor = TimeSpan.FromMinutes(1);

    // The cookie is rewritten at most this often just to move LastSeen forward.
    private static readonly TimeSpan SeenStep = TimeSpan.FromSeconds(15);

    // Requests sent together, or before the browser has the new cookie, carry the same refresh token.
    // The API treats a second use of it as theft and ends the session, so they all share one swap.
    private static readonly ConcurrentDictionary<string, SharedSwap> Swaps = new();

    private sealed record SharedSwap(Lazy<Task<LoginResponse?>> Swap, DateTimeOffset Until);

    public static string LoginRedirectUri(RedirectContext<CookieAuthenticationOptions> context)
    {
        var request = context.Request;
        // The browser resumes a login redirect with GET, so only keep a page that was requested with GET.
        bool returnToPage = HttpMethods.IsGet(request.Method) &&
            context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<DashboardRefreshAttribute>() is null;
        if (!context.HttpContext.Items.ContainsKey(IdleExpiredItem))
            return returnToPage ? context.RedirectUri : (request.PathBase + context.Options.LoginPath).ToUriComponent();

        string expiredPage = (request.PathBase + new PathString("/session-expired")).ToUriComponent();
        return returnToPage
            ? expiredPage + QueryString.Create("returnUrl", request.PathBase + request.Path + request.QueryString).ToUriComponent()
            : expiredPage;
    }

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        ClaimsPrincipal? user = context.Principal;
        ApiSession? api = user?.ApiSession();
        if (user is null || api is null)
        {
            // A cookie made before refresh tokens or auto-logout: sign in again.
            await SignOutAsync(context);
            return;
        }

        IServiceProvider services = context.HttpContext.RequestServices;
        bool background = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<DashboardRefreshAttribute>() is not null;
        DateTimeOffset now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        var auth = services.GetRequiredService<AuthApiClient>();

        if (now - api.LastSeen >= TimeSpan.FromMinutes(api.IdleMinutes))
        {
            await auth.LogoutAsync(api.Refresh);
            context.HttpContext.Items[IdleExpiredItem] = true;
            await SignOutAsync(context);
            return;
        }

        ClaimsPrincipal principal;
        DateTimeOffset? cookieExpires;
        if (api.AccessExpiresAt - Margin <= now)
        {
            LoginResponse? next;
            try
            {
                next = await Share(api.Refresh, now, () => auth.RefreshAsync(api.Refresh));
            }
            catch (ApiException)
            {
                // API down or rate limited: keep the cookie. The page shows the API error; the next request tries again.
                Swaps.TryRemove(api.Refresh, out _);
                return;
            }
            if (next is null)
            {
                await SignOutAsync(context);
                return;
            }
            // Also picks up a new inactivity limit saved in Enterprise settings.
            principal = CurrentUser.Create(next, background ? api.LastSeen : now);
            cookieExpires = next.RefreshExpiresAt;
        }
        else if (!background && now - api.LastSeen >= SeenStep)
        {
            principal = CurrentUser.Create(user.Id(), user.DisplayName(), user.Email(), user.Role(), user.ZoneId(),
                api with { LastSeen = now });
            cookieExpires = context.Properties.ExpiresUtc;
        }
        else
        {
            return;
        }

        // This request already uses the new principal; the new cookie keeps it for the next ones.
        context.ReplacePrincipal(principal);
        await context.HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties
            {
                ExpiresUtc = cookieExpires,
                AllowRefresh = false,
                IsPersistent = context.Properties.IsPersistent,
            });
    }

    private static Task<LoginResponse?> Share(string refreshToken, DateTimeOffset now, Func<Task<LoginResponse?>> swap)
    {
        foreach (var (key, old) in Swaps)
        {
            if (old.Until < now) Swaps.TryRemove(key, out _);
        }
        // Lazy: when two requests race in GetOrAdd, only the stored one runs the swap.
        return Swaps.GetOrAdd(refreshToken, _ => new SharedSwap(new Lazy<Task<LoginResponse?>>(swap), now + ShareFor)).Swap.Value;
    }

    private static async Task SignOutAsync(CookieValidatePrincipalContext context)
    {
        context.RejectPrincipal();
        await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
