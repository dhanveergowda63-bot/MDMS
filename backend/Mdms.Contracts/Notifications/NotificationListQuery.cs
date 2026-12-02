using System.ComponentModel.DataAnnotations;
using Mdms.Contracts.Common;

namespace Mdms.Contracts.Notifications;

public sealed class NotificationListQuery : PageQuery
{
    // Nullable so a missing value is null (caught by [Required]) instead of 0.
    // Phase 2: taken from the token instead.
    [Required]
    public int? UserId { get; set; }

    public bool? Unread { get; set; }
}
