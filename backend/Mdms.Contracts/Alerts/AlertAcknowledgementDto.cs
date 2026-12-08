namespace Mdms.Contracts.Alerts;

/// <summary>The saved lifecycle state returned by acknowledgement and resolution.</summary>
public sealed record AlertAcknowledgementDto
{
    public int Id { get; init; }
    public int MeterId { get; init; }
    public int ZoneId { get; init; }
    public string Status { get; init; } = string.Empty;
    public int? StatusChangedBy { get; init; }
    public DateTimeOffset? StatusChangedAt { get; init; }
    public string? StatusChangeNote { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }
}
