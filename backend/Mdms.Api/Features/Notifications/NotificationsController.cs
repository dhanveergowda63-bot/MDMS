using Mdms.Contracts.Common;
using Mdms.Contracts.Notifications;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Api.Features.Notifications;

[ApiController]
[Produces("application/json")]
[Route("api/v1/notifications")]
public sealed class NotificationsController(NotificationQueries queries) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<NotificationDto>>> List([FromQuery] NotificationListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);
}