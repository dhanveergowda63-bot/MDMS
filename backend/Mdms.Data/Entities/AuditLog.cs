using System.Net;

namespace Mdms.Data.Entities;

/// <summary>
/// Append-only. ZoneId is the zone the change affects: zone admins see rows with their ZoneId,
/// enterprise sees all, rows with no zone are enterprise-only.
/// </summary>
public class AuditLog
{
    public long LogId { get; set; }

    /// <summary>Null for actions without a signed-in user (e.g. a failed login with an unknown email).</summary>
    public int? UserId { get; set; }

    public int? ZoneId { get; set; }
    public DateTimeOffset LoggedAt { get; set; }
    public string ActionType { get; set; } = null!;
    public string ResourceType { get; set; } = null!;
    public string? ResourceId { get; set; }
    public string Status { get; set; } = null!;

    /// <summary>Extra context as JSON (jsonb). Never put passwords or tokens here.</summary>
    public string? DetailsJson { get; set; }

    public IPAddress? IpAddress { get; set; }

    public User? User { get; set; }
    public Zone? Zone { get; set; }
}
