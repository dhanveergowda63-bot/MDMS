using Mdms.Api.Features.Users;
using Mdms.Contracts.Profile;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Security.CurrentUser;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Profile;

// The caller's own account. The user id always comes from the token.
[ApiController]
[Produces("application/json")]
[Route("api/v1/me")]
public sealed class ProfileController(MdmsDbContext db, ICurrentUser user, UserQueries users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<UserDto>> Get(CancellationToken ct)
    {
        var profile = await users.GetAsync(user.UserId, ct);
        return profile is null ? NotFound() : profile;
    }

    [HttpPut]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<UserDto>> Update(UpdateProfileRequest request, CancellationToken ct)
    {
        int userId = user.UserId;
        var entity = await db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if(entity is null)
        {
            return NotFound();
        }
        
        entity.Name = request.Name.Trim();
        entity.Phone = request.Phone.Trim();
        await db.SaveChangesAsync(ct);

        var profile = await users.GetAsync(userId, ct);
        return profile is null ? NotFound() : profile;
    }
}