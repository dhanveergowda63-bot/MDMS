using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Notifications;

[ApiController]
[Produces("application/json")]
[Route("api/v1/notifications")]
public sealed class NotificationsController(NotificationQueries queries, NotificationCommands commands, ICurrentUser user) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificationDto>>> List([FromQuery] NotificationListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpPost("{id:int:min(1)}/read")]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> MarkRead(int id, CancellationToken ct) =>
        await commands.MarkReadAsync(user.UserId, id, ct) ? NoContent() : NotFound();

    [HttpPost("read-all")]
    public async Task<ActionResult<object>> MarkAllRead(CancellationToken ct) =>
        Ok(new { updated = await commands.MarkAllReadAsync(user.UserId, ct) });
}
