using System.Net.Http.Headers;
using Mdms.Web.Infrastructure.Auth;

namespace Mdms.Web.Services.ApiClient;

/// <summary>
/// Adds "Authorization: Bearer &lt;token&gt;" to every API call, using the token
/// saved in the signed-in user's cookie at login. Signed-out calls (the login itself) go without.
/// </summary>
public sealed class BearerTokenHandler(IHttpContextAccessor accessor) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        string? token = accessor.HttpContext?.User.ApiToken();
        if (!string.IsNullOrEmpty(token))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return base.SendAsync(request, ct);
    }
}
