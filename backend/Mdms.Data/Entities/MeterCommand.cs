namespace Mdms.Data.Entities;

/// The command for one meter inside a bulk request; the Worker updates it.
public class MeterCommand
{
    public int MeterCommandId { get; set; }
    public int BulkCommandRequestId { get; set; }
    public int MeterId { get; set; }

    /// One of <see cref="CommandStatus"/>.
    public string Status { get; set; } = null!;

    /// What the simulated meter answered, or why it failed.
    public string? Result { get; set; }

    public int Attempts { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? StartedAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }

    public BulkCommandRequest Request { get; set; } = null!;
    public Meter Meter { get; set; } = null!;
}