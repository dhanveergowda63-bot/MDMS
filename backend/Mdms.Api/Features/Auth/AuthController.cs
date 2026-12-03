using Mdms.Contracts.Auth;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Login;
using Mdms.Security.Passwords;
using Mdms.Security.Tokens;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Auth;

[ApiController]
[Route("api/v1/auth")]
public sealed class AuthController(
    MdmsDbContext db,
    IPasswordHasher hasher,
    LoginLockoutPolicy lockout,
    IJwtTokenService jwt) : ControllerBase
{
    [HttpPost("login")]
    [AllowAnonymous]
    public async Task<ActionResult<LoginResponse>> Login(LoginRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        var user = await db.Users
            .FirstOrDefaultAsync(u => u.Email == email, ct);

        if(user is null)
        {
            hasher.VerifyAgainstDummy(request.Password);
            return Unauthorized();
        }

        var lockoutState = new LockoutState(user.FailedLogins, user.LockedUntil);
        if (lockout.IsLocked(lockoutState) || user.Status != ActiveStatus.Active)
        {
            return Unauthorized();
        }
        
        var passwordHash = new PasswordHash(user.PasswordHash, user.Salt, user.KdfIterations);
        if (!hasher.Verify(request.Password, passwordHash))
        {
            var failedState = lockout.RegisterFailure(lockoutState);
            user.FailedLogins = failedState.FailedLogins;
            user.LockedUntil = failedState.LockedUntil;
            await db.SaveChangesAsync(ct);
            return Unauthorized();
        }

        user.FailedLogins = 0;
        user.LockedUntil = null;
        user.LastLoginAt = DateTimeOffset.UtcNow;
        await db.SaveChangesAsync(ct);

        var token = jwt.CreateAccessToken(user.UserId, user.Role, user.ZoneId);
        return Ok(new LoginResponse
        {
            Token = token.Token,
            ExpiresAt = token.ExpiresAt,
            User = new LoginUserDto
            {
                Id = user.UserId,
                Name = user.Name,
                Email = user.Email,
                Role = user.Role,
                ZoneId = user.ZoneId
            }
        });
    }
}