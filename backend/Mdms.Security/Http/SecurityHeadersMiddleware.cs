using Microsoft.AspNetCore.Http;

namespace Mdms.Security.Http;

/// <summary>
/// Hardening headers for a JSON API. The API serves no HTML except the API docs,
/// so the CSP blocks everything and is skipped only for the docs paths.
/// </summary>
internal sealed class SecurityHeadersMiddleware(RequestDelegate next)
{
    private static readonly string[] DocsPaths = ["/swagger", "/scalar", "/openapi"];

    public Task InvokeAsync(HttpContext context)
    {
        bool isDocs = DocsPaths.Any(p => context.Request.Path.StartsWithSegments(p, StringComparison.OrdinalIgnoreCase));

        context.Response.OnStarting(() =>
        {
            IHeaderDictionary h = context.Response.Headers;
            h.XContentTypeOptions = "nosniff";
            h.XFrameOptions = "DENY";
            h["Referrer-Policy"] = "no-referrer";
            h["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
            if (!isDocs)
            {
                h.ContentSecurityPolicy = "default-src 'none'; frame-ancestors 'none'";
            }
            // Responses carry personal data; keep them out of shared and browser caches.
            if (!h.ContainsKey("Cache-Control"))
            {
                h.CacheControl = "no-store";
            }
            return Task.CompletedTask;
        });

        return next(context);
    }
}
