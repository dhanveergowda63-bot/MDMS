using Mdms.Contracts.Auth;

namespace Mdms.Web.Services.ApiClient;

/// <summary>POST /api/v1/auth/login</summary>
public sealed class AuthApiClient(HttpClient http, ILogger<AuthApiClient> logger) : ApiClientBase(http, logger)
{

    /// The token and user, or null when the email/password is wrong, the account is locked
    /// or deactivated (the API answers 401 for all of them, so no account details leak).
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

    /// <summary>POST /api/v1/auth/refresh: a new token pair, or null when the API session is over.</summary>
    public async Task<LoginResponse?> RefreshAsync(string refreshToken, CancellationToken ct = default)
    {
        try
        {
            return await PostAsync<LoginResponse>("api/v1/auth/refresh", new RefreshRequest { RefreshToken = refreshToken }, ct);
        }
        catch (ApiUnauthorizedException)
        {
            return null;
        }
    }

    /// <summary>POST /api/v1/auth/logout. Best effort: signing out of the site never fails because of it.</summary>
    public async Task LogoutAsync(string refreshToken, CancellationToken ct = default)
    {
        try
        {
            await PostAsync("api/v1/auth/logout", new RefreshRequest { RefreshToken = refreshToken }, ct);
        }
        catch (ApiException)
        {
            // API down: the refresh token still expires on its own.
        }
    }

        /// <summary>Asks the API to email a reset link. Same result whether or not the email exists.</summary>
    public Task RequestResetAsync(string email, CancellationToken ct = default) =>
        PostAsync("api/v1/auth/forgot-password", new ForgotPasswordRequest { Email = email, App = "csharp" }, ct); // link opens this app, not React

    /// <summary>"valid", "expired", "used" or "invalid".</summary>
    public async Task<string> CheckResetLinkAsync(string token, CancellationToken ct = default) =>
        (await GetAsync<ResetLinkStatusResponse>($"api/v1/auth/reset-password/{Uri.EscapeDataString(token)}", null, ct)).Status;

    /// <summary>Throws ApiValidationException: a "Token" error = link problem, "NewPassword" = weak password.</summary>
    public Task ResetPasswordAsync(string token, string newPassword, CancellationToken ct = default) =>
        PostAsync("api/v1/auth/reset-password", new ResetPasswordRequest { Token = token, NewPassword = newPassword }, ct);
}
