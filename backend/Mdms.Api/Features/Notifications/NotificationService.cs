using Mdms.Api.Features.Users;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Messaging.Email;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Notifications;

/// The notification types MDMS sends. The text is shown to the user as it is.
public static class NotificationTypes
{
    public const string BillGenerated = "Bill generated";
    public const string PaymentDueSoon = "Payment due soon";
    public const string PaymentOverdue = "Payment overdue";
    public const string PaymentReceived = "Payment received";
    public const string PaymentFailed = "Payment failed";
    public const string Alert = "Alert";
}

/// The one place that notifies a user: saves the in-app notification, then sends
/// an email and a (simulated) SMS only when the user has that channel turned on.
/// Call it after your own change is saved; it never throws because a channel failed.

public sealed class NotificationService(
    MdmsDbContext db,
    UserCommands preferences,
    TimeProvider clock,
    ILogger<NotificationService> logger,
    IEmailSender? emailSender = null) 
{
    public async Task NotifyAsync(int userId, string type, string title, string message, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new { u.Name, u.Email, u.Phone })
            .FirstOrDefaultAsync(ct);
        if (user is null)
        {
            logger.LogWarning("Notification for missing user {UserId} skipped", userId);
            return;
        }

        DateTimeOffset now = clock.GetUtcNow();
        var notification = new Notification
        {
            UserId = userId,
            Type = type,
            Title = title,
            Message = message,
            CreatedAt = now,
        };
        db.Notifications.Add(notification);

        NotificationPreferencesDto prefs = await preferences.GetPreferencesAsync(userId, ct)
            ?? new NotificationPreferencesDto { Email = true, Sms = false };

        if (prefs.Email)
        {
            bool sent = await TrySendEmailAsync(user.Email, user.Name, title, message, ct);
            AddMessage(notification, userId, MessageChannel.Email, user.Email, $"{title}: {message}", sent, now);
        }

        if (prefs.Sms)
        {
            
            bool sent = !string.IsNullOrWhiteSpace(user.Phone);
            AddMessage(notification, userId, MessageChannel.Sms, user.Phone, $"MDMS: {title}. {message}", sent, now);
        }

        await db.SaveChangesAsync(ct);
    }

    private async Task<bool> TrySendEmailAsync(string email, string name, string title, string message, CancellationToken ct)
    {
        if (emailSender is null)
        {
            logger.LogInformation("Email not sent for \"{Title}\": SMTP is not configured", title);
            return false;
        }

        try
        {
            await emailSender.SendNotificationAsync(email, name, title, message, ct);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogWarning(ex, "Email not sent for \"{Title}\"", title);
            return false;
        }
    }

    private void AddMessage(Notification notification, int userId, string channel, string? recipient, string content, bool sent, DateTimeOffset now) =>
        db.Messages.Add(new Message
        {
            UserId = userId,
            Notification = notification,
            Channel = channel,
            Recipient = recipient,
            Content = content,
            Sent = sent,
            CreatedAt = now,
        });
}