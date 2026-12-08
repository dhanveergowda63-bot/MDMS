using Mdms.Api.Features.Users;
using Mdms.Contracts.Settings;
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

/// Delivers in-app, email and simulated SMS notifications. Call after the source change commits.

public sealed class NotificationService(
    MdmsDbContext db,
    UserCommands preferences,
    TimeProvider clock,
    ILogger<NotificationService> logger,
    IEmailSender? emailSender = null)
{
    public Task NotifyAsync(int userId, string type, string title, string message, CancellationToken ct) =>
        NotifyAsync(userId, type, title, message, new ChannelsDto { InApp = true, Email = true, Sms = true }, null, ct);

    internal async Task NotifyAsync(int userId, string type, string title, string message, ChannelsDto allowed,
        string? destination, CancellationToken ct)
    {
        if (!allowed.InApp && !allowed.Email && !allowed.Sms) return;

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
        Notification? notification = null;
        if (allowed.InApp)
        {
            notification = new Notification
            {
                UserId = userId,
                Type = type,
                Title = title,
                Message = message,
                CreatedAt = now,
            };
            db.Notifications.Add(notification);
        }

        bool email = false;
        bool sms = false;
        if (allowed.Email || allowed.Sms)
        {
            NotificationPreferencesDto prefs = await preferences.GetPreferencesAsync(userId, ct)
                ?? new NotificationPreferencesDto { Email = true, Sms = false };
            email = allowed.Email && prefs.Email;
            sms = allowed.Sms && prefs.Sms;
        }

        if (email)
        {
            bool sent = await TrySendEmailAsync(userId, user.Email, user.Name, title, message, destination, ct);
            AddMessage(notification, userId, MessageChannel.Email, user.Email, $"{title}: {message}", sent, now);
        }

        if (sms)
        {
            bool sent = !string.IsNullOrWhiteSpace(user.Phone);
            AddMessage(notification, userId, MessageChannel.Sms, user.Phone, $"MDMS: {title}. {message}", sent, now);
        }

        if (notification is not null || email || sms) await db.SaveChangesAsync(ct);
    }

    private async Task<bool> TrySendEmailAsync(int userId, string email, string name, string title, string message,
        string? destination, CancellationToken ct)
    {
        if (emailSender is null)
        {
            logger.LogInformation("Email notification for user {UserId} skipped because SMTP is not configured.", userId);
            return false;
        }

        try
        {
            if (destination is null)
            {
                await emailSender.SendNotificationAsync(email, name, title, message, ct);
            }
            else
            {
                using var sendTimeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
                sendTimeout.CancelAfter(TimeSpan.FromSeconds(15));
                await emailSender.SendNotificationAsync(email, name, title, message, destination, sendTimeout.Token);
            }
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException || destination is not null && !ct.IsCancellationRequested)
        {
            logger.LogWarning("Email notification for user {UserId} failed or was unconfirmed ({ErrorType}).",
                userId, ex.GetType().Name);
            return false;
        }
    }

    private void AddMessage(Notification? notification, int userId, string channel, string? recipient, string content, bool sent, DateTimeOffset now) =>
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
