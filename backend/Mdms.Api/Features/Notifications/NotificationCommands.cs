using Mdms.Data;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Notifications;

/// <summary>Marks the caller's notifications as read.</summary>
public sealed class NotificationCommands(MdmsDbContext db)
{
    /// <summary>False when the notification is not the user's (someone else's looks like "not found").</summary>
    public async Task<bool> MarkReadAsync(int userId, int notificationId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        int found = await db.Notifications
            .Where(n => n.NotificationId == notificationId && n.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, n => n.ReadAt ?? now), ct);
        return found > 0;
    }

    /// <summary>The number of notifications that were unread.</summary>
    public async Task<int> MarkAllReadAsync(int userId, CancellationToken ct)
    {
        var now = DateTimeOffset.UtcNow;
        return await db.Notifications
            .Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);
    }
}
