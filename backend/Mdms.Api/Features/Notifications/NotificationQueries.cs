using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;
using Mdms.Data;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Notifications;

public sealed class NotificationQueries(MdmsDbContext db)
{
    public async Task<PagedResult<NotificationDto>> ListAsync(NotificationListQuery q, CancellationToken ct)
    {
         var query = db.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == q.UserId)
            .Select(n => new NotificationDto
            {
                Id = n.NotificationId,
                Type = n.Type,
                Title = n.Title,
                Message = n.Message,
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