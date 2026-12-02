namespace Mdms.Contracts.Alerts;

public sealed record AlertDto
{
    public int Id { get; init; }
    public int MeterId { get; init; }
    public string MeterNumber {get;init;} = string.Empty;
    public string Type { get; init; } = string.Empty;
    public string Severity { get; init; } = string.Empty;
    public string Status { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public DateTimeOffset CreatedAt { get; init; }
    public DateTimeOffset? ResolvedAt { get; init; }

    public int ZoneId {get;init;}
    public string ZoneName {get;init;} = string.Empty;

}