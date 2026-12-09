using System.Text.Json.Serialization;

namespace Mdms.Contracts.Readings;

public sealed record IngestReadingsResult(
    int Received,
    int Accepted,
    int Skipped,
    int Rejected,
    IReadOnlyList<IngestReadingResult> Results);

public sealed record IngestReadingResult(
    int Index,
    int? MeterId,
    DateTimeOffset? ReadAt,
    IngestReadingStatus Status,
    string? Reason = null);

[JsonConverter(typeof(JsonStringEnumConverter<IngestReadingStatus>))]
public enum IngestReadingStatus
{
    Accepted,
    Skipped,
    Rejected,
}
