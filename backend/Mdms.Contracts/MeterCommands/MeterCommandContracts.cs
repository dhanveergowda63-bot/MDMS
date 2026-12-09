using System.ComponentModel.DataAnnotations;

namespace Mdms.Contracts.MeterCommands;

/// POST /api/v1/meter-commands/bulk
public sealed class CreateBulkCommandRequest
{
    /// Ping or LatestReading.
    [Required, AllowedValues("Ping", "LatestReading")]
    public string CommandType { get; set; } = string.Empty;

    /// The meters to send the command to.
    [Required]
    [MinLength(1, ErrorMessage = "Pick at least one meter.")]
    [MaxLength(100, ErrorMessage = "Pick at most 100 meters.")]
    public List<int> MeterIds { get; set; } = [];
}

/// GET /api/v1/meter-commands/{id}: the request and how far it got.
public sealed record BulkCommandSummaryDto
{
    public int Id { get; init; }
    public string CommandType { get; init; } = string.Empty;
    public string RequestedBy { get; init; } = string.Empty;
    public string? ZoneName { get; init; }
    public DateTimeOffset CreatedAt { get; init; }

    public int Total { get; init; }

    /// Pending, Queued or Processing.
    public int Waiting { get; init; }
    public int Succeeded { get; init; }
    public int Failed { get; init; }

    /// "Running" while any command is waiting, then "Completed".
    public string Status { get; init; } = string.Empty;
}

/// GET /api/v1/meter-commands/{id}/commands: one row per meter.
public sealed record MeterCommandDto
{
    public int Id { get; init; }
    public int MeterId { get; init; }
    public string MeterNumber { get; init; } = string.Empty;

    /// Pending, Queued, Processing, Succeeded or Failed.
    public string Status { get; init; } = string.Empty;

    /// What the simulated meter answered, or why it failed.
    public string? Result { get; init; }

    public int Attempts { get; init; }
    public DateTimeOffset? CompletedAt { get; init; }
}

/// The RabbitMQ message: only the id, the Worker reads the rest from the database.
public sealed record MeterCommandMessage(int MeterCommandId);