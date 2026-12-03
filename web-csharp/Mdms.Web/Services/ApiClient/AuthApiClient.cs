using Mdms.Contracts.Auth;

namespace Mdms.Web.Services.ApiClient;

/// <summary>POST /api/v1/auth/login</summary>
public sealed class AuthApiClient(HttpClient http, ILogger<AuthApiClient> logger) : ApiClientBase(http, logger)
{
    /// <summary>
    /// The token and user, or null when the email/password is wrong, the account is locked
    /// or deactivated (the API answers 401 for all of them, so no account details leak).
    /// </summary>
    public async Task<LoginResponse?> LoginAsync(string email, string password, CancellationToken ct = default)
    {
        try
        {
            return await PostAsync<LoginResponse>("api/v1/auth/login", new LoginRequest { Email = email, Password = password }, ct);
        }
        catch (ApiUnauthorizedException)
        {
            return null;
        }
    }
}
