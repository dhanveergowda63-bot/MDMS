namespace Mdms.Contracts.Auth;

// Shape agreed with web-react (features/auth/services/authService.ts).
public sealed record LoginResponse
{
    public string Token { get; init; } = string.Empty;
    public DateTimeOffset ExpiresAt { get; init; }
    public LoginUserDto User { get; init; } = new();
    public string RefreshToken { get; init; } = string.Empty;
    public DateTimeOffset RefreshExpiresAt { get; init; }
    // Enterprise "Auto-logout after inactivity": the client signs out after this many idle minutes.
    public int IdleTimeoutMinutes { get; init; }
}

public sealed record LoginUserDto
{
    public int Id { get; init; }
    public string Name { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public int? ZoneId { get; init; }
}
