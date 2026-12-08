using Mdms.Api.Features.AuditLogs;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Settings;

public sealed record RetentionResult(
    DateTimeOffset ReadingsBefore, int Readings,
    DateTimeOffset AlertsBefore, int Alerts,
    DateTimeOffset AuditLogsBefore, int AuditLogs);

/// <summary>Deletes data older than the Enterprise data retention settings.</summary>
public sealed class RetentionCleanup(MdmsDbContext db, SettingsQueries settings, AuditWriter audit, TimeProvider clock)
{
    /// <summary>Null when there are no Enterprise settings. A dry run only counts.</summary>
    public async Task<RetentionResult?> RunAsync(bool dryRun, CancellationToken ct)
    {
        var s = await settings.GetEnterpriseAsync(ct);
        if (s is null) return null;

        var now = clock.GetUtcNow();
        var readingsBefore = now.AddMonths(-s.DataRetention.MeterReadingsMonths);
        var alertsBefore = now.AddMonths(-s.DataRetention.AlertsMonths);
        var auditBefore = now.AddDays(-s.Policies.AuditLogRetentionDays);

        var readings = db.MeterReadings.Where(r => r.ReadAt < readingsBefore);
        // Open and acknowledged alerts stay until someone resolves them, however old they are.
        var alerts = db.Alerts.Where(a => a.Status == AlertStatus.Resolved && a.ResolvedAt < alertsBefore);
        var logs = db.AuditLogs.Where(l => l.LoggedAt < auditBefore);

        if (dryRun)
        {
            return new(readingsBefore, await readings.CountAsync(ct),
                alertsBefore, await alerts.CountAsync(ct),
                auditBefore, await logs.CountAsync(ct));
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        int r = await readings.ExecuteDeleteAsync(ct);
        int a = await alerts.ExecuteDeleteAsync(ct);
        int l = await logs.ExecuteDeleteAsync(ct);
        audit.Add("Retention cleanup", "Settings", $"{r} readings, {a} alerts, {l} audit logs", zoneId: null);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);

        return new(readingsBefore, r, alertsBefore, a, auditBefore, l);
    }
}