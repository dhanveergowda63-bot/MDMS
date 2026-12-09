using Mdms.Contracts.Settings;
using Mdms.Data;
using Mdms.Data.Entities;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Notifications;

/// <summary>Hands newly committed automatic alerts to the shared notification service.</summary>
internal sealed class AutomaticAlertNotifications(
    IServiceScopeFactory scopes, ILogger<AutomaticAlertNotifications> logger)
{
    public async Task SendAsync(IReadOnlyList<int> alertIds, CancellationToken ct)
    {
        if (alertIds.Count == 0) return;

        List<RecipientKey> keys;
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
            keys = await EligibleRecipients(db).Where(recipient => alertIds.Contains(recipient.AlertId))
                .OrderBy(recipient => recipient.AlertId)
                .ThenBy(recipient => recipient.UserId)
                .Select(recipient => new RecipientKey(recipient.AlertId, recipient.UserId))
                .ToListAsync(ct);
        }
        catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
        {
            logger.LogWarning("Could not select notification recipients for {AlertCount} committed alerts ({ErrorType}).",
                alertIds.Count, error.GetType().Name);
            return;
        }

        foreach (var key in keys)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                // Recheck ownership, account status and channels before dispatch. Separate scopes
                // keep a failed SaveChanges from leaking tracked rows into the next recipient.
                await using var scope = scopes.CreateAsyncScope();
                var db = scope.ServiceProvider.GetRequiredService<MdmsDbContext>();
                var recipient = await EligibleRecipients(db).SingleOrDefaultAsync(
                    recipient => recipient.AlertId == key.AlertId && recipient.UserId == key.UserId, ct);
                if (recipient is null) continue;

                var notifications = scope.ServiceProvider.GetRequiredService<NotificationService>();
                await notifications.NotifyAsync(key.UserId, NotificationTypes.Alert, TitleFor(recipient.AlertType),
                    $"{recipient.Severity} · {recipient.Message}", recipient.Channels,
                    AlertNotificationLinks.ForRole(recipient.Role) ?? "/", ct);
            }
            catch (Exception error) when (error is not OperationCanceledException || !ct.IsCancellationRequested)
            {
                logger.LogWarning("Notification for committed alert {AlertId} and user {UserId} failed or was unconfirmed ({ErrorType}).",
                    key.AlertId, key.UserId, error.GetType().Name);
            }
        }
    }

    private static IQueryable<Recipient> EligibleRecipients(MdmsDbContext db) =>
        from alert in db.Alerts.AsNoTracking()
        join zone in db.ZoneSettings.AsNoTracking() on alert.Meter.ZoneId equals zone.ZoneId
        join user in db.Users.AsNoTracking() on (int?)zone.ZoneId equals user.ZoneId
        where AlertType.Automatic.Contains(alert.Type) && user.Status == ActiveStatus.Active
            && (user.Role == RoleValues.Customer && user.UserId == alert.Meter.OwnerId
                || alert.Severity == AlertSeverity.Critical && user.Role == RoleValues.ZoneAdmin)
            && (zone.NotifyInApp || zone.NotifyEmail || zone.NotifySms)
        select new Recipient
        {
            AlertId = alert.AlertId,
            UserId = user.UserId,
            Role = user.Role,
            AlertType = alert.Type,
            Severity = alert.Severity,
            Message = alert.Message,
            Channels = new ChannelsDto { InApp = zone.NotifyInApp, Email = zone.NotifyEmail, Sms = zone.NotifySms },
        };

    private static string TitleFor(string type) => type switch
    {
        AlertType.HighConsumption => "High consumption detected",
        AlertType.LowConsumption => "Low consumption detected",
        AlertType.AbnormalReading => "Abnormal meter reading frequency",
        AlertType.InactiveMeter => "Meter communication inactive",
        _ => type,
    };

    private sealed record RecipientKey(int AlertId, int UserId);

    private sealed class Recipient
    {
        public int AlertId { get; init; }
        public int UserId { get; init; }
        public required string Role { get; init; }
        public required string AlertType { get; init; }
        public required string Severity { get; init; }
        public required string Message { get; init; }
        public required ChannelsDto Channels { get; init; }
    }
}

internal static class AlertNotificationLinks
{
    public static string? ForRole(string role) => role switch
    {
        RoleValues.Customer => "/user/meter-data",
        RoleValues.ZoneAdmin => "/zone/alerts",
        _ => null,
    };
}
