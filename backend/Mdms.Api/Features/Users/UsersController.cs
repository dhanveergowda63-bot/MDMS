using System.ComponentModel.DataAnnotations;
using System.Security.Cryptography;
using Mdms.Api.Features.AuditLogs;
using Mdms.Contracts.Common;
using Mdms.Contracts.Users;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Mdms.Security.CurrentUser;
using Mdms.Security.Passwords;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Users;

[ApiController]
[Produces("application/json")]
[Route("api/v1/users")]
public sealed class UsersController(AuditWriter audit, UserQueries queries, MdmsDbContext db, ICurrentUser user, IPasswordHasher hasher) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<UserDto>>> List([FromQuery] UserListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<UserDto>> Get(int id, CancellationToken ct)
    {
        var user = await queries.GetAsync(id, ct);
        return user is null ? NotFound() : user;
    }

    [HttpGet("stats")]
    public async Task<ActionResult<UserStatsDto>> GetStats([FromQuery, BindRequired, Range(2000, 2100)] int year, CancellationToken ct) =>
        await queries.StatsAsync(year, ct);

    [HttpPost]
    [Authorize(Policy = Policies.ZoneAdmin)]
    [ProducesResponseType<UserDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<UserDto>> Create(CreateCustomerRequest request, CancellationToken ct)
    {
        var email = request.Email.Trim().ToLowerInvariant();

        if (await db.Users.AnyAsync(x => x.Email == email, ct))
            return Problem(
                statusCode: StatusCodes.Status409Conflict,
                title: $"A user with the email {email} already exists.");

        var hash = hasher.Hash(Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)));
        var customer = new User
        {
            Name = request.Name.Trim(),
            Email = email,
            Phone = request.Phone.Trim(),
            Role = RoleValues.Customer,
            ZoneId = user.RequireZoneId(),
            Status = ActiveStatus.Active,
            PasswordHash = hash.Hash,
            Salt = hash.Salt,
            KdfIterations = hash.Iterations,
        };

        db.Users.Add(customer);
        await db.SaveChangesAsync(ct);

        audit.Add("Add customer", "User", customer.UserId, customer.ZoneId);
        await db.SaveChangesAsync(ct);

        var created = await queries.GetAsync(customer.UserId, ct);
        return CreatedAtAction(nameof(Get), new { id = customer.UserId }, created);
    }

    [HttpPost("status")]
    [Authorize(Policy = Policies.ZoneAdmin)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<object>> ChangeStatus(ChangeCustomerStatusRequest request, CancellationToken ct)
    {
        var ids = request.UserIds.Distinct().ToList();
        
        var customers = await queries.Project()
            .Where(u => ids.Contains(u.Id) && u.Role == RoleValues.Customer)
            .Select(u => new { u.Id, u.ZoneId })
            .ToListAsync(ct);
        if (customers.Count != ids.Count)
        {
            return NotFound();
        }

        DateTimeOffset? deactivatedAt = request.Status == ActiveStatus.Deactivated ? DateTimeOffset.UtcNow : null;

        int updated = await db.Users
            .Where(u => ids.Contains(u.UserId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(u => u.Status, request.Status)
                .SetProperty(u => u.DeactivatedAt, deactivatedAt), ct);
        string action = request.Status == ActiveStatus.Active ? "Activate customer" : "Deactivate customer";
        foreach (var c in customers)
        {
            audit.Add(action, "User", c.Id, c.ZoneId);
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { updated });
    }

}