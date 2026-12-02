namespace Mdms.Data.Seed;

internal sealed record DbJson(List<JsonZone> Zones, List<JsonUser> Users);

internal sealed record JsonZone(
    string Id,
    string Name,
    string Location,
    string Pincode,
    string Description,
    string Status
);

internal sealed record JsonUser(
    string Id,
    string Name,
    string Email,
    string? Phone,
    string Role,
    string? ZoneId,
    string Status,
    DateOnly JoinedOn
);