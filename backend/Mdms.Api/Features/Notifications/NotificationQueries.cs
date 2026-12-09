using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;
using Mdms.Data;
using Mdms.Security.CurrentUser;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Notifications;

public sealed class NotificationQueries(MdmsDbContext db, ICurrentUser user)
{
    public async Task<PagedResult<NotificationDto>> ListAsync(NotificationListQuery q, CancellationToken ct)
    {
         int userId = user.UserId;
         string? alertLink = AlertNotificationLinks.ForRole(user.Role);
         var query = db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId)
            .Select(n => new NotificationDto
            {
                Id = n.NotificationId,
                Type = n.Type,
                Title = n.Title,
                Message = n.Message,
                Link = n.Type == NotificationTypes.Alert ? alertLink : null,
                CreatedAt = n.CreatedAt,
                ReadAt = n.ReadAt,
                Read = n.ReadAt != null,
            });

        if(q.Unread == true)
        {
            query = query.Where(n => !n.Read);
        }
        
        int total = await query.CountAsync(ct);

        var items = await query
            .OrderByDescending(n => n.CreatedAt)
            .ThenBy(n => n.Id)
            .Skip((q.Page - 1) * q.PageSize)
            .Take(q.PageSize)
            .ToListAsync(ct);

        return new PagedResult<NotificationDto>(items, q.Page, q.PageSize, total);
    }
}
