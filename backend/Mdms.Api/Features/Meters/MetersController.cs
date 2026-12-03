using Mdms.Api.Features.AuditLogs;
using Mdms.Api.Features.Users;
using Mdms.Contracts.Common;
using Mdms.Contracts.Meters;
using Mdms.Data;
using Mdms.Data.Entities;
using Mdms.Security.Authorization;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace Mdms.Api.Features.Meters;

[ApiController]
[Produces("application/json")]
[Route("api/v1/meters")]
public sealed class MetersController(AuditWriter audit, MeterQueries queries, MdmsDbContext db, UserQueries users) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<PagedResult<MeterDto>>> List([FromQuery] MeterListQuery query, CancellationToken ct) =>
        await queries.ListAsync(query, ct);

    [HttpGet("{id:int:min(1)}")]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterDto>> Get(int id, CancellationToken ct)
    {
        var meter = await queries.GetAsync(id, ct);
        return meter is null ? NotFound() : meter;
    }

    [HttpPost]
    [Authorize(Policy = Policies.ZoneAdmin)]
    [ProducesResponseType<MeterDto>(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status409Conflict)]
    public async Task<ActionResult<MeterDto>> Create(CreateMeterRequest request, CancellationToken ct)
    {

        var owner = await users.Project().FirstOrDefaultAsync(u => u.Id == request.OwnerId, ct);
        if (owner is null || owner.Role != RoleValues.Customer || owner.Status != ActiveStatus.Active)
        {
            ModelState.AddModelError(nameof(request.OwnerId), "Choose an active customer of your zone.");
            return ValidationProblem(ModelState);
        }
        
        var todayIst = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        if (request.InstalledOn > todayIst)
        {
            ModelState.AddModelError(nameof(request.InstalledOn), "Installation date cannot be in the future.");
            return ValidationProblem(ModelState);
        }
        var number = request.MeterNumber.Trim().ToUpperInvariant();
        if (await db.Meters.AnyAsync(m => m.MeterNumber == number, ct))
        {
            return Problem(statusCode: StatusCodes.Status409Conflict, title: $"Meter {number} already exists.");
        }
            

        var meter = new Meter
        {
            MeterNumber = number,
            OwnerId = owner.Id,
            ZoneId = owner.ZoneId!.Value,
            Address = request.Address.Trim(),
            TariffCategory = request.TariffCategory,
            InstalledOn = request.InstalledOn!.Value,
            Status = MeterStatus.Active,
        };
        db.Meters.Add(meter);
        audit.Add("Add meter", "Meter", number, owner.ZoneId);
        await db.SaveChangesAsync(ct);

        var created = await queries.GetAsync(meter.MeterId, ct);
        return CreatedAtAction(nameof(Get), new { id = meter.MeterId }, created);
    }

    [HttpPost("status")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<object>> ChangeStatus(ChangeMeterStatusRequest request, CancellationToken ct)
    {
        var ids = request.MeterIds.Distinct().ToList();
        
        var meters = await queries.Project()
            .Where(m => ids.Contains(m.Id))
            .Select(m => new { m.MeterNumber, m.ZoneId })
            .ToListAsync(ct);
        if (meters.Count != ids.Count)
        {
            return NotFound();
        }

        DateTimeOffset? deactivatedAt = request.Status == MeterStatus.Deactivated ? DateTimeOffset.UtcNow : null;

        int updated = await db.Meters
            .Where(m => ids.Contains(m.MeterId))
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.Status, request.Status)
                .SetProperty(m => m.DeactivatedAt, deactivatedAt), ct);
        string action = request.Status == MeterStatus.Active ? "Activate meter" : "Deactivate meter";
        foreach (var m in meters)
        {
            audit.Add(action, "Meter", m.MeterNumber, m.ZoneId);
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { updated });
    }

    [HttpPut("{id:int:min(1)}")]
    [Authorize(Policy = Policies.EnterpriseOrZoneAdmin)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<MeterDto>> Update(int id, UpdateMeterRequest request, CancellationToken ct)
    {
        if(!await queries.Project().AnyAsync(m => m.Id == id, ct))
        {
            return NotFound();
        }
        var meter = await db.Meters.FirstAsync(m => m.MeterId == id, ct);
        var owner = await users.Project().FirstOrDefaultAsync(u => u.Id == request.OwnerId, ct);
        bool sameOwner = request.OwnerId == meter.OwnerId;
        // A meter never leaves its zone, also when the enterprise edits it.
        if(owner is null || owner.Role != RoleValues.Customer || owner.ZoneId != meter.ZoneId
            || !sameOwner && owner.Status != ActiveStatus.Active)
        {
            ModelState.AddModelError(nameof(request.OwnerId), "Choose an active customer of the meter's zone.");
            return ValidationProblem(ModelState);
        }

        var todayIst = DateOnly.FromDateTime(DateTimeOffset.UtcNow.ToOffset(TimeSpan.FromHours(5.5)).DateTime);
        if (request.InstalledOn > todayIst)
        {
            ModelState.AddModelError(nameof(request.InstalledOn), "Installation date cannot be in the future.");
            return ValidationProblem(ModelState);
        }

        meter.OwnerId = owner.Id;
        meter.Address = request.Address.Trim();
        meter.TariffCategory = request.TariffCategory;
        meter.InstalledOn = request.InstalledOn!.Value;
        audit.Add("Update meter", "Meter", meter.MeterNumber, meter.ZoneId);
        await db.SaveChangesAsync(ct);

        return (await queries.GetAsync(id, ct))!;
    }
}