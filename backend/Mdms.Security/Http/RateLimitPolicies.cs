using System.Globalization;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.RateLimiting;

namespace Mdms.Security.Http;

/// <summary>Rate limits per client IP. Use [EnableRateLimiting(RateLimitPolicies.Auth)] on login and password reset.</summary>
public static class RateLimitPolicies
{
    /// <summary>10 requests per minute per IP: slows down password guessing and reset-email spam.</summary>
    public const string Auth = "auth";

    private const int AuthPermits = 10;
    private const int GlobalPermitsPerMinute = 300;

    internal static void Configure(RateLimiterOptions options)
    {
        options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

        // Safety net for every endpoint.
        options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext, string>(ctx =>
            RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = GlobalPermitsPerMinute,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

        options.AddPolicy(Auth, ctx =>
            RateLimitPartition.GetFixedWindowLimiter(ClientKey(ctx), _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = AuthPermits,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));

        options.OnRejected = (context, _) =>
        {
            if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
            {
                context.HttpContext.Response.Headers.RetryAfter =
                    ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString(CultureInfo.InvariantCulture);
            }
            return ValueTask.CompletedTask;
        };
    }

    // Behind a reverse proxy this is the proxy's IP unless UseForwardedHeaders runs first.
    private static string ClientKey(HttpContext ctx) =>
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown";
}
