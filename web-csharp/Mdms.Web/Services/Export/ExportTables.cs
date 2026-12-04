using Mdms.Contracts.AuditLogs;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Web.Infrastructure.Auth;

namespace Mdms.Web.Services.Export;

/// <summary>The columns of each CSV export; the same for the zone admin and the enterprise.</summary>
public static class ExportTables
{
    public static CsvFile Meters(IEnumerable<MeterDto> meters)
    {
        var csv = new CsvFile("Meter number", "Owner", "Owner ID", "Zone", "Address", "Tariff", "Status", "Installed on",
            "Last reading (kWh)", "Last reading at (IST)", "Latitude", "Longitude");
        foreach (var m in meters)
        {
            csv.Row(m.MeterNumber, m.OwnerName, m.OwnerId, m.ZoneName, m.Address, m.TariffCategory, m.Status, m.InstalledOn,
                m.LastReadingKwh, m.LastReadingAt, m.Latitude, m.Longitude);
        }
        return csv;
    }

    public static CsvFile Users(IEnumerable<UserDto> users)
    {
        var csv = new CsvFile("User ID", "Name", "Email", "Phone", "Role", "Zone", "Status", "Meters", "Created at (IST)");
        foreach (var u in users)
        {
            csv.Row(u.Id, u.Name, u.Email, u.Phone, Roles.Label(u.Role), u.ZoneName, u.Status, u.MeterCount, u.CreatedAt);
        }
        return csv;
    }

    public static CsvFile AuditLogs(IEnumerable<AuditLogDto> logs)
    {
        var csv = new CsvFile("Log ID", "Timestamp (IST)", "User", "Role", "Zone ID", "Action", "Resource type", "Resource ID", "Status");
        foreach (var l in logs)
        {
            csv.Row(l.Id, l.LoggedAt, l.UserName, l.Role is null ? null : Roles.Label(l.Role), l.ZoneId, l.ActionType,
                l.ResourceType, l.ResourceId, l.Status);
        }
        return csv;
    }
}
