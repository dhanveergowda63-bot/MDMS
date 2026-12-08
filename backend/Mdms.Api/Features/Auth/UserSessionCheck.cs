using Microsoft.EntityFrameworkCore;
using Mdms.Data;
using Mdms.Security.CurrentUser;
using Mdms.Data.Entities;

namespace Mdms.Api.Features.Auth;

public sealed class UserSessionCheck(MdmsDbContext db) : IUserSessionCheck
{
    public async Task<bool> IsValidAsync(int userId, DateTimeOffset issuedAt, CancellationToken ct)
    {
        var user = await db.Users.AsNoTracking()
            .Where(u => u.UserId == userId)
            .Select(u => new { u.Status, u.PasswordChangedAt })
            .FirstOrDefaultAsync(ct);

        if (user is null || user.Status != ActiveStatus.Active)
        {
            return false;
        }

        var changedAt = DateTimeOffset.FromUnixTimeSeconds(user.PasswordChangedAt.ToUnixTimeSeconds());

        return issuedAt >= changedAt;
    }
}