using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Users;
using Mdms.Contracts.Profile;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.CurrentUser;
using Mdms.Security.Http;
using Mdms.Security.Passwords;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Profile;

// The caller's own account. The user id always comes from the token.
[ApiController]
[Produces("application/json")]
[Route("api/v1/me")]
public sealed class ProfileController(AuditWriter audit, MdmsDbContext db, ICurrentUser user, UserQueries users, IPasswordHasher hasher) : ControllerBase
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
        audit.Add("Update profile", "User", entity.UserId, entity.ZoneId);
        await db.SaveChangesAsync(ct);

        var profile = await users.GetAsync(userId, ct);
        return profile is null ? NotFound() : profile;
    }

    [HttpPut("password")]
    [EnableRateLimiting(RateLimitPolicies.Auth)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ChangePassword(ChangePasswordRequest request, CancellationToken ct)
    {
        int userId = user.UserId;
        var entity = await db.Users
            .FirstOrDefaultAsync(u => u.UserId == userId, ct);
        if (entity is null)
        {
            return NotFound();
        }

        var stored = new PasswordHash(entity.PasswordHash, entity.Salt, entity.KdfIterations);
        if (!hasher.Verify(request.CurrentPassword, stored))
        {
            ModelState.AddModelError(nameof(request.CurrentPassword), "The current password is incorrect.");
            audit.Add("Change password", "User", entity.UserId, entity.ZoneId, AuditStatus.Failed);
            await db.SaveChangesAsync(ct);
            return ValidationProblem(ModelState);
        }

        if (hasher.Verify(request.NewPassword, stored))
        {
            ModelState.AddModelError(nameof(request.NewPassword), "The new password must be different from the current one.");
            return ValidationProblem(ModelState);
        }

        var errors = PasswordPolicy.Validate(request.NewPassword, entity.Email);
        foreach (var error in errors)
        {
            ModelState.AddModelError(nameof(request.NewPassword), error);
        }

        if (errors.Count > 0)
        {
            return ValidationProblem(ModelState);
        }

        var hash = hasher.Hash(request.NewPassword);
        entity.PasswordHash = hash.Hash;
        entity.Salt = hash.Salt;
        entity.KdfIterations = hash.Iterations;
        entity.PasswordChangedAt = DateTimeOffset.UtcNow;
        audit.Add("Change password", "User", entity.UserId, entity.ZoneId);
        await db.SaveChangesAsync(ct);

        return NoContent();
    }
}