using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Mdms.Security.Authentication;

public sealed class SimulatorApiKeyHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IConfiguration configuration) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "SimulatorApiKey";
    private const string HeaderName = "X-Simulator-Api-Key";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // In Development JWT can be disabled, leaving this as the only registered scheme.
        // Authenticate only on endpoints that explicitly select it, even if it becomes the default.
        var authorization = Context.GetEndpoint()?.Metadata.GetOrderedMetadata<IAuthorizeData>();
        if (authorization?.Any(data => data.AuthenticationSchemes == SchemeName) != true)
            return Task.FromResult(AuthenticateResult.NoResult());

        string? expected = configuration["Simulator:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected) ||
            !Request.Headers.TryGetValue(HeaderName, out var values) ||
            values.Count != 1 || values[0] is not { } supplied || string.IsNullOrWhiteSpace(supplied) ||
            !CryptographicOperations.FixedTimeEquals(Hash(expected), Hash(supplied)))
        {
            return Task.FromResult(AuthenticateResult.Fail("Simulator credentials are missing or invalid."));
        }

        var principal = new ClaimsPrincipal(new ClaimsIdentity(SchemeName));
        return Task.FromResult(AuthenticateResult.Success(new AuthenticationTicket(principal, SchemeName)));
    }

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
