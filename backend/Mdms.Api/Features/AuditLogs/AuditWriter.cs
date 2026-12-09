using System.Globalization;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.CurrentUser;

namespace Mdms.Api.Features.AuditLogs;

/// <summary>
/// Adds audit rows to the current DbContext; they are saved by the caller's SaveChangesAsync,
/// in the same transaction as the change itself.
/// </summary>
public sealed class AuditWriter(MdmsDbContext db, ICurrentUser user, IHttpContextAccessor http, TimeProvider clock)
{
    public void Add(string action, string resourceType, string? resourceId, int? zoneId, string status = AuditStatus.Success,
        int? actorId = null, string? detailsJson = null)
    {
        db.AuditLogs.Add(new AuditLog
        {
            UserId = actorId ?? (user.IsAuthenticated ? user.UserId : null),
            ZoneId       = zoneId,
            LoggedAt     = clock.GetUtcNow(),
            ActionType   = action,
            ResourceType = resourceType,
            ResourceId   = resourceId,
            Status       = status,
            DetailsJson  = detailsJson,
            IpAddress    = http.HttpContext?.Connection.RemoteIpAddress    
        });
        
    }
    public void Add(string action, string resourceType, int resourceId, int? zoneId, string status = AuditStatus.Success,
        string? detailsJson = null) =>
        Add(action, resourceType, resourceId.ToString(CultureInfo.InvariantCulture), zoneId, status, detailsJson: detailsJson);
}
