namespace Mdms.Contracts.Notifications;

public sealed record NotificationDto
{
    public int Id { get; init; }
    public string Type { get; init; } = string.Empty;
    public string Title { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public string? Link { get; init; }
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ReadAt { get; init; }

    // Not stored: derived from ReadAt (the React app expects a flag).
    public bool Read { get; init; }
}
