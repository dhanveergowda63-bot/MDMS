using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace Mdms.Contracts.Readings;

public sealed class IngestReadingsRequest
{
    public const int MaxBatchSize = 500;

    [Required, MinLength(1), MaxLength(MaxBatchSize)]
    public IngestReading?[] Readings { get; init; } = [];
}

public sealed class IngestReading
{
    [JsonNumberHandling(JsonNumberHandling.Strict)]
    public int? MeterId { get; init; }

    [JsonConverter(typeof(IngestTimestampConverter))]
    public DateTimeOffset? ReadAt { get; init; }

    [JsonConverter(typeof(IngestRegisterConverter))]
    public decimal? RegisterKwh { get; init; }
}
