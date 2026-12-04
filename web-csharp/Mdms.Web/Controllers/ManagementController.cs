using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

[Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin)]
[AutoValidateAntiforgeryToken]
public sealed class ManagementController(ZonesApiClient zones, MetersApiClient meters, UsersApiClient users,
    TimeProvider clock) : Controller
{
    private bool Enterprise => Request.Path.StartsWithSegments("/enterprise");
    private string Workspace => Enterprise ? "enterprise" : "zone";
    private bool AllowedWorkspace => User.IsInRole(Enterprise ? Roles.Enterprise : Roles.ZoneAdmin);
    private bool CanManageZone(int? zone) => Enterprise || zone == User.RequireZoneId();
    private bool CanManageUser(UserDto account) => CanManageZone(account.ZoneId)
        && (account.Role == Roles.Customer || Enterprise && account.Role == Roles.ZoneAdmin);

    [Authorize(Policy = Policies.Enterprise)]
    [HttpGet("/enterprise/zones/new")]
    public IActionResult NewZone() => View("ZoneForm", new CreateZoneRequest());

    [Authorize(Policy = Policies.Enterprise)]
    [HttpPost("/enterprise/zones/new")]
    public async Task<IActionResult> NewZone(CreateZoneRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("ZoneForm", request);
        try
        {
            var zone = await zones.CreateAsync(request, ct);
            TempData["Toast"] = $"Zone {zone.Name} was created.";
            return RedirectToAction(nameof(EnterpriseController.Zones), "Enterprise");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View("ZoneForm", request);
    }

    [Authorize(Policy = Policies.Enterprise)]
    [HttpGet("/enterprise/zones/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditZone(int id, CancellationToken ct)
    {
        var zone = await zones.GetAsync(id, ct);
        return View("ZoneForm", new ZoneDetailsRequest
        {
            Name = zone.Name, Location = zone.Location, Pincode = zone.Pincode, Description = zone.Description ?? "",
            Latitude = zone.Latitude, Longitude = zone.Longitude
        });
    }

    [Authorize(Policy = Policies.Enterprise)]
    [HttpPost("/enterprise/zones/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditZone(int id, ZoneDetailsRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("ZoneForm", request);
        try
        {
            await zones.UpdateAsync(id, request, ct);
            TempData["Toast"] = "Zone details saved.";
            return Redirect($"/enterprise/zones/{id}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View("ZoneForm", request);
    }

    [Authorize(Policy = Policies.Enterprise)]
    [HttpGet("/enterprise/zones/{id:int:min(1)}/delete")]
    public async Task<IActionResult> ConfirmDeleteZone(int id, CancellationToken ct) =>
        View("DeleteZone", await zones.GetAsync(id, ct));

    [Authorize(Policy = Policies.Enterprise)]
    [HttpPost("/enterprise/zones/{id:int:min(1)}/delete")]
    public async Task<IActionResult> DeleteZone(int id, CancellationToken ct)
    {
        try
        {
            await zones.DeleteAsync(id, ct);
            TempData["Toast"] = "Zone deleted.";
            return RedirectToAction(nameof(EnterpriseController.Zones), "Enterprise");
        }
        catch (ApiConflictException ex)
        {
            ModelState.AddModelError("", ex.Message);
            return View("DeleteZone", await zones.GetAsync(id, ct));
        }
    }

    [Authorize(Policy = Policies.ZoneAdmin)]
    [HttpGet("/zone/users/new")]
    public IActionResult NewCustomer() => View("UserForm", new UpdateUserRequest());

    [Authorize(Policy = Policies.ZoneAdmin)]
    [HttpPost("/zone/users/new")]
    public async Task<IActionResult> NewCustomer(UpdateUserRequest request, CancellationToken ct)
    {
        if (!ModelState.IsValid) return View("UserForm", request);
        try
        {
            var account = await users.CreateAsync(new CreateCustomerRequest
            {
                Name = request.Name, Email = request.Email, Phone = request.Phone
            }, ct);
            TempData["Toast"] = $"Customer {account.Name} was created.";
            return Redirect($"/zone/users/{account.Id}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View("UserForm", request);
    }

    [HttpGet("/zone/users/{id:int:min(1)}")]
    [HttpGet("/enterprise/users/{id:int:min(1)}")]
    public async Task<IActionResult> UserDetails(int id, int page = 1, CancellationToken ct = default)
    {
        if (!AllowedWorkspace) return Forbid();
        var account = await users.GetAsync(id, ct);
        if (!Enterprise && !CanManageUser(account)) return NotFound();
        var list = account.Role == Roles.Customer
            ? await meters.ListAsync(new MeterListQuery { OwnerId = id, ZoneId = account.ZoneId, Page = Math.Max(1, page), PageSize = 10 }, ct)
            : null;
        return View(new ManagedUserViewModel(Workspace, account, list, CanManageUser(account)));
    }

    [HttpGet("/zone/users/{id:int:min(1)}/edit")]
    [HttpGet("/enterprise/users/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditUser(int id, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var account = await users.GetAsync(id, ct);
        if (!CanManageUser(account)) return NotFound();
        return View("UserForm", new UpdateUserRequest { Name = account.Name, Email = account.Email, Phone = account.Phone ?? "" });
    }

    [HttpPost("/zone/users/{id:int:min(1)}/edit")]
    [HttpPost("/enterprise/users/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditUser(int id, UpdateUserRequest request, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var account = await users.GetAsync(id, ct);
        if (!CanManageUser(account)) return NotFound();
        if (!ModelState.IsValid) return View("UserForm", request);
        try
        {
            await users.UpdateAsync(id, request, ct);
            TempData["Toast"] = "Account details saved.";
            return Redirect($"/{Workspace}/users/{id}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View("UserForm", request);
    }

    [Authorize(Policy = Policies.ZoneAdmin)]
    [HttpGet("/zone/meters/new")]
    public Task<IActionResult> NewMeter(CancellationToken ct) =>
        MeterForm(new UpdateMeterRequest { InstalledOn = Today }, User.RequireZoneId(), null, ct);

    [Authorize(Policy = Policies.ZoneAdmin)]
    [HttpPost("/zone/meters/new")]
    public async Task<IActionResult> NewMeter(CreateMeterRequest request, CancellationToken ct)
    {
        if (request.InstalledOn > Today) ModelState.AddModelError(nameof(request.InstalledOn), "Installation date cannot be in the future.");
        if (ModelState.IsValid)
        {
            try
            {
                var meter = await meters.CreateAsync(request, ct);
                TempData["Toast"] = $"Meter {meter.MeterNumber} was added.";
                return Redirect($"/zone/meters/{meter.Id}");
            }
            catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
            catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        }
        return await MeterForm(new UpdateMeterRequest
        {
            OwnerId = request.OwnerId, Address = request.Address, TariffCategory = request.TariffCategory, InstalledOn = request.InstalledOn
        }, User.RequireZoneId(), null, ct);
    }

    [HttpGet("/zone/meters/{id:int:min(1)}/edit")]
    [HttpGet("/enterprise/meters/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditMeter(int id, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var meter = await meters.GetAsync(id, ct);
        if (!CanManageZone(meter.ZoneId)) return NotFound();
        return await MeterForm(new UpdateMeterRequest
        {
            OwnerId = meter.OwnerId, Address = meter.Address, TariffCategory = meter.TariffCategory, InstalledOn = meter.InstalledOn
        }, meter.ZoneId, meter, ct);
    }

    [HttpPost("/zone/meters/{id:int:min(1)}/edit")]
    [HttpPost("/enterprise/meters/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditMeter(int id, UpdateMeterRequest request, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var meter = await meters.GetAsync(id, ct);
        if (!CanManageZone(meter.ZoneId)) return NotFound();
        if (request.InstalledOn > Today) ModelState.AddModelError(nameof(request.InstalledOn), "Installation date cannot be in the future.");
        if (ModelState.IsValid)
        {
            try
            {
                await meters.UpdateAsync(id, request, ct);
                TempData["Toast"] = "Meter details saved.";
                return Redirect($"/{Workspace}/meters/{id}");
            }
            catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
            catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        }
        return await MeterForm(request, meter.ZoneId, meter, ct);
    }

    [HttpGet("/{area:regex(^(zone|enterprise)$)}/{entity:regex(^(zones|meters|users)$)}/status")]
    public async Task<IActionResult> ConfirmStatus(string entity, List<int> ids, string status, CancellationToken ct)
    {
        if (!AllowedWorkspace || entity == "zones" && !Enterprise) return Forbid();
        if (!ValidStatus(ids, status)) return BadRequest();
        return View("ConfirmStatus", await StatusModel(entity, ids, status, ct));
    }

    [HttpPost("/{area:regex(^(zone|enterprise)$)}/{entity:regex(^(zones|meters|users)$)}/status")]
    public async Task<IActionResult> ChangeStatus(string entity, List<int> ids, string status, CancellationToken ct)
    {
        if (!AllowedWorkspace || entity == "zones" && !Enterprise) return Forbid();
        if (!ValidStatus(ids, status)) return BadRequest();
        try
        {
            var result = entity switch
            {
                "zones" => await zones.SetStatusAsync(ids, status, ct),
                "meters" => await meters.SetStatusAsync(ids, status, ct),
                _ => await users.SetStatusAsync(ids, status, ct)
            };
            TempData["Toast"] = $"{result.Updated} {(result.Updated == 1 ? "record" : "records")} updated.";
            return Redirect($"/{Workspace}/{entity}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View("ConfirmStatus", await StatusModel(entity, ids, status, ct));
    }

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    private async Task<IActionResult> MeterForm(UpdateMeterRequest request, int zoneId, MeterDto? meter, CancellationToken ct)
    {
        ViewData["Meter"] = meter;
        ViewData["Owners"] = await users.AllAsync(zoneId, Roles.Customer, "Active", ct);
        return View("MeterForm", request);
    }

    private bool ValidStatus(List<int> ids, string status) =>
        ModelState.IsValid && ids.Count is > 0 and <= 200 && ids.All(id => id > 0)
        && (status == "Active" || status == "Deactivated");

    private async Task<StatusConfirmationViewModel> StatusModel(string entity, List<int> ids, string status, CancellationToken ct)
    {
        string label = ids.Count == 1 ? $"Record #{ids[0]}" : $"{ids.Count} selected records";
        ZoneImpactDto? impact = null;
        if (ids.Count == 1)
        {
            int id = ids[0];
            if (entity == "zones")
            {
                label = (await zones.GetAsync(id, ct)).Name;
                if (status == "Deactivated") impact = await zones.ImpactAsync(id, ct);
            }
            else if (entity == "meters")
            {
                var meter = await meters.GetAsync(id, ct);
                if (!CanManageZone(meter.ZoneId)) throw new ApiNotFoundException("meter");
                label = meter.MeterNumber;
            }
            else
            {
                var account = await users.GetAsync(id, ct);
                if (!CanManageUser(account)) throw new ApiNotFoundException("user");
                label = account.Name;
            }
        }
        return new(Workspace, entity, ids, status, label, impact);
    }
}
