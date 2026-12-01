using System.Globalization;
using System.Security.Claims;
using Mdms.Security.Authorization;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Http;

namespace Mdms.Security.CurrentUser;

public sealed class HttpCurrentUser(IHttpContextAccessor accessor) : ICurrentUser
{
    private ClaimsPrincipal? Principal => accessor.HttpContext?.User;

    public bool IsAuthenticated => Principal?.Identity?.IsAuthenticated == true;

    public int UserId => ParseInt(RequireClaim(SecurityClaims.UserId))
        ?? throw new UnauthorizedAccessException("Invalid user id claim.");

    public string Role
    {
        get
        {
            string role = RequireClaim(SecurityClaims.Role);
            return Roles.IsValid(role) ? role : throw new UnauthorizedAccessException("Invalid role claim.");
        }
    }

    public int? ZoneId
    {
        get
        {
            string? raw = Principal?.FindFirstValue(SecurityClaims.ZoneId);
            if (raw is null)
            {
                return null;
            }
            return ParseInt(raw) ?? throw new UnauthorizedAccessException("Invalid zone claim.");
        }
    }

    public bool IsInRole(string role) => IsAuthenticated && string.Equals(Role, role, StringComparison.Ordinal);

    public int RequireZoneId() =>
        ZoneId ?? throw new UnauthorizedAccessException("This action needs a zone-bound user.");

    private string RequireClaim(string type)
    {
        if (!IsAuthenticated)
        {
            throw new UnauthorizedAccessException("No authenticated user.");
        }
        return Principal!.FindFirstValue(type)
            ?? throw new UnauthorizedAccessException($"Missing '{type}' claim.");
    }

    private static int? ParseInt(string value) =>
        int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out int result) && result > 0
            ? result
            : null;
}
