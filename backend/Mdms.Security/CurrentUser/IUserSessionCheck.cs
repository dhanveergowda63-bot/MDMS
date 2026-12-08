namespace Mdms.Security.CurrentUser;

/// <summary>
/// True when the user still exists, is active and the token was issued after the last password change.
/// </summary>
public interface IUserSessionCheck
{
    Task<bool> IsValidAsync(int userId, DateTimeOffset issuedAt, CancellationToken ct);

    
}
