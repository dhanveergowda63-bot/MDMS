namespace Mdms.Contracts.AuditLogs;

public sealed record AuditLogDto
{
    public long Id { get; init; }
    public DateTimeOffset LoggedAt { get; init; }

    // Null when the action had no known user (e.g. a failed login with an unknown email).
    public int? UserId { get; init; }
    public string? UserName { get; init; }
    public string? Role { get; init; }

    public int? ZoneId { get; init; }
    public string ActionType { get; init; } = string.Empty;
    public string ResourceType { get; init; } = string.Empty;
    public string? ResourceId { get; init; }
    public string Status { get; init; } = string.Empty;
}
