using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;
using Mdms.Data;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Notifications;

[ApiController]
[Produces("application/json")]
[Route("api/v1/notifications")]
public sealed class NotificationsController(NotificationQueries queries, MdmsDbContext db, ICurrentUser user) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificationDto>>> List([FromQuery] NotificationListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpPost("{id:int:min(1)}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct)
    {
        int userId = user.UserId;
        var now = DateTimeOffset.UtcNow;

        // Only the caller's own notification; someone else's looks like "not found".
        int found = await db.Notifications
            .Where(n => n.NotificationId == id && n.UserId == userId)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, n => n.ReadAt ?? now), ct);

        return found == 0 ? NotFound() : NoContent();
    }

    [HttpPost("read-all")]
    public async Task<ActionResult<object>> MarkAllRead(CancellationToken ct)
    {
        int userId = user.UserId;
        var now = DateTimeOffset.UtcNow;

        int updated = await db.Notifications
            .Where(n => n.UserId == userId && n.ReadAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.ReadAt, now), ct);

        return Ok(new { updated });
    }
}