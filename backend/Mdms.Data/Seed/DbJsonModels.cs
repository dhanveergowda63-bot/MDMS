using System.Text.Json;

namespace Mdms.Data.Seed;

internal sealed record DbJson(
    List<JsonZone> Zones, 
    List<JsonUser> Users, 
    List<JsonZoneSettings> ZoneSettings, 
    List<JsonMeter> Meters, 
    List<JsonBill> Bills, 
    List<JsonAlert> Alerts, 
    List<JsonNotification> Notifications, 
    List<JsonAuditLog> AuditLogs,
    List<JsonMeterReading> MeterReadings,
    List<JsonHourlyReading> HourlyReadings, 
    List<JsonBillDay> BillDays,
    JsonElement EnterpriseSettings);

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

internal sealed record JsonZoneSettings(
    string ZoneId, 
    JsonThresholds Thresholds, 
    JsonChannels Channels
);
internal sealed record JsonThresholds(
    decimal HighConsumptionKwh, 
    decimal LowConsumptionKwh, 
    int AbnormalReadingsPerDay, 
    int InactiveMeterHours
);
internal sealed record JsonChannels(
    bool Email, 
    bool Sms, 
    bool InApp
);

internal sealed record JsonMeter(
    string Id, 
    string OwnerId, 
    string ZoneId, 
    string Address, 
    string Status,
    DateOnly InstalledDate, 
    string TariffCategory
);

internal sealed record JsonBill(
    string Id, 
    string CustomerId, 
    string Month, 
    decimal UnitsKwh, 
    decimal Amount,
    DateOnly GeneratedOn, 
    DateOnly DueDate, 
    string Status, 
    DateOnly? PaidOn
);

internal sealed record JsonAlert(
    string Id, 
    string MeterId, 
    string Type, 
    string Severity, 
    string Status,
    string Message, 
    DateTimeOffset CreatedAt
);

internal sealed record JsonNotification(
    string Id, 
    string UserId, 
    string Type, 
    string Title, 
    string Message,
    DateTimeOffset CreatedAt, 
    bool Read
);

internal sealed record JsonAuditLog(
    string Id, 
    DateTimeOffset Timestamp, 
    string UserId, 
    string Action, 
    string Resource, 
    string Status
);

internal sealed record JsonMeterReading(
    string MeterId, 
    DateOnly Date, 
    decimal ReadingKwh, 
    decimal ConsumptionKwh
);

internal sealed record JsonHourlyReading(
    string MeterId, 
    DateOnly Date, 
    string Hour,
    decimal ConsumptionKwh
);

internal sealed record JsonBillDay(
    string BillId, 
    string MeterId, 
    DateOnly Date, 
    decimal ReadingKwh, 
    decimal ConsumptionKwh, 
    decimal Cost
);