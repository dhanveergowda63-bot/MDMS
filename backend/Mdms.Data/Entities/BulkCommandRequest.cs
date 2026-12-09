namespace Mdms.Data.Entities;

/// One admin request that sends the same command to many meters.
public class BulkCommandRequest
{
    public int BulkCommandRequestId { get; set; }
    public int RequestedBy { get; set; }

    /// The zone admin's zone; null when an Enterprise user sent it.
    public int? ZoneId { get; set; }

    /// One of <see cref="CommandType"/>.
    public string CommandType { get; set; } = null!;

    public DateTimeOffset CreatedAt { get; set; }

    public User RequestedByUser { get; set; } = null!;
    public Zone? Zone { get; set; }
    public List<MeterCommand> Commands { get; set; } = [];
}