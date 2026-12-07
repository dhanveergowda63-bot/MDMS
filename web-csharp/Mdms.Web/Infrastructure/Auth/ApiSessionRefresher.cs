using System.Collections.Concurrent;
using System.Security.Claims;
using Mdms.Contracts.Auth;
using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

namespace Mdms.Web.Infrastructure.Auth;

/// <summary>
/// Runs for every request with the sign-in cookie (CookieAuthenticationEvents.OnValidatePrincipal).
/// When the API access token in the cookie is about to expire, it swaps the refresh token for a new
/// pair and rewrites the cookie. When the API says the session is over, it signs the user out.
/// </summary>
public static class ApiSessionRefresher
{
    // Swap early: the token must still be valid when the API call arrives.
    private static readonly TimeSpan Margin = TimeSpan.FromSeconds(60);

    // How long a finished swap is kept for requests that still carry the old cookie.
    private static readonly TimeSpan ShareFor = TimeSpan.FromMinutes(1);

    // Requests sent together, or before the browser has the new cookie, carry the same refresh token.
    // The API treats a second use of it as theft and ends the session, so they all share one swap.
    private static readonly ConcurrentDictionary<string, SharedSwap> Swaps = new();

    private sealed record SharedSwap(Lazy<Task<LoginResponse?>> Swap, DateTimeOffset Until);

    public static async Task ValidateAsync(CookieValidatePrincipalContext context)
    {
        ApiTokens? tokens = context.Principal?.ApiTokens();
        if (tokens is null)
        {
            // A cookie made before refresh tokens: sign in again.
            await SignOutAsync(context);
            return;
        }

        IServiceProvider services = context.HttpContext.RequestServices;
        DateTimeOffset now = services.GetRequiredService<TimeProvider>().GetUtcNow();
        if (tokens.AccessExpiresAt - Margin > now) return;

        var auth = services.GetRequiredService<AuthApiClient>();
        LoginResponse? next;
        try
        {
            next = await Share(tokens.Refresh, now, () => auth.RefreshAsync(tokens.Refresh));
        }
        catch (ApiException)
        {
            // API down or rate limited: keep the cookie. The page shows the API error; the next request tries again.
            Swaps.TryRemove(tokens.Refresh, out _);
            return;
        }

        if (next is null)
        {
            await SignOutAsync(context);
            return;
        }

        ClaimsPrincipal principal = CurrentUser.Create(next);
        // This request already uses the new token; the new cookie keeps it for the next ones.
        context.ReplacePrincipal(principal);
        await context.HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal,
            new AuthenticationProperties
            {
                ExpiresUtc = next.RefreshExpiresAt,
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
