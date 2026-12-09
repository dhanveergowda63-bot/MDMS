namespace Mdms.Data.Entities;

// Allowed values of the text columns; the CHECK constraints in the configurations use the same lists.

public static class RoleValues
{
    public const string Enterprise = "enterprise";
    public const string ZoneAdmin = "zone_admin";
    public const string Customer = "customer";
    public static readonly string[] All = [Enterprise, ZoneAdmin, Customer];
}

public static class ActiveStatus
{
    public const string Active = "Active";
    public const string Deactivated = "Deactivated";
    public static readonly string[] All = [Active, Deactivated];
}

public static class MeterStatus
{
    public const string Active = "Active";
    public const string Pending = "Pending";
    public const string Deactivated = "Deactivated";
    public static readonly string[] All = [Active, Pending, Deactivated];
}

public static class TariffCategory
{
    public const string Domestic = "Domestic";
    public const string Commercial = "Commercial";
    public const string Industrial = "Industrial";
    public static readonly string[] All = [Domestic, Commercial, Industrial];
}

public static class AlertType
{
    public const string HighConsumption = "High consumption";
    public const string LowConsumption = "Low consumption";
    public const string AbnormalReading = "Abnormal reading";
    public const string InactiveMeter = "Inactive meter";
    public const string TamperDetected = "Tamper detected";

    public static readonly string[] Automatic = [HighConsumption, LowConsumption, AbnormalReading, InactiveMeter];
}

public static class AlertSeverity
{
    public const string Critical = "Critical";
    public const string Warning = "Warning";
    public const string Info = "Info";
    public static readonly string[] All = [Critical, Warning, Info];
}

public static class AlertStatus
{
    public const string Open = "Open";
    public const string Acknowledged = "Acknowledged";
    public const string Resolved = "Resolved";
    public static readonly string[] All = [Open, Acknowledged, Resolved];
}

public static class BillStatus
{
    public const string Pending = "Pending";
    public const string Paid = "Paid";
    public const string Overdue = "Overdue";
    public static readonly string[] All = [Pending, Paid, Overdue];
}

public static class AuditStatus
{
    public const string Success = "Success";
    public const string Failed = "Failed";
    public static readonly string[] All = [Success, Failed];
}

public static class ReadingSource
{
    public const string SmartMeter = "SmartMeter";
    public const string Manual = "Manual";
    public const string Estimated = "Estimated";
    public static readonly string[] All = [SmartMeter, Manual, Estimated];
}


public static class MessageChannel
{
    public const string Email = "Email";
    public const string Sms = "Sms";
    public static readonly string[] All = [Email, Sms];
}


public static class PaymentMethod
{
    public const string Upi = "UPI";
    public const string Card = "Card";
    public const string NetBanking = "NetBanking";
    public static readonly string[] All = [Upi, Card, NetBanking];
}

public static class PaymentStatus
{
    public const string Success = "Success";
    public const string Failed = "Failed";
    public static readonly string[] All = [Success, Failed];
}

public static class CommandType
{
    public const string Ping = "Ping";
    public const string LatestReading = "LatestReading";
    public static readonly string[] All = [Ping, LatestReading];
}

public static class CommandStatus
{
    public const string Pending = "Pending";
    public const string Queued = "Queued";
    public const string Processing = "Processing";
    public const string Succeeded = "Succeeded";
    public const string Failed = "Failed";
    public static readonly string[] All = [Pending, Queued, Processing, Succeeded, Failed];
}