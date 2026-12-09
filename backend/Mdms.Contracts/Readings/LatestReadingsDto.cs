namespace Mdms.Contracts.Readings;

public sealed record LatestReadingDto(long ReadingId, DateTimeOffset ReadAt, decimal RegisterKwh, decimal ConsumptionKwh);

public sealed record LatestReadingsDto(
    int MeterId,
    IReadOnlyList<LatestReadingDto> Readings,
    DateTimeOffset? NextCursor,
    bool HasMore,
    DateTimeOffset ServerTime);
