namespace Mdms.Security.CurrentUser;

/// <summary>
/// The caller, read from the validated access token. Zone-scoped queries must use
/// <see cref="RequireZoneId"/>, never a zoneId taken from the route, query or body.
/// </summary>
public interface ICurrentUser
{
    bool IsAuthenticated { get; }

    /// <summary>Throws <see cref="UnauthorizedAccessException"/> when there is no authenticated caller.</summary>
    int UserId { get; }

    /// <summary>One of <see cref="Authorization.Roles"/>. Throws when not authenticated.</summary>
    string Role { get; }

    /// <summary>Null for enterprise users.</summary>
    int? ZoneId { get; }

    bool IsInRole(string role);

    /// <summary>Zone of a zone admin or customer. Throws when the caller has no zone.</summary>
    int RequireZoneId();
}
