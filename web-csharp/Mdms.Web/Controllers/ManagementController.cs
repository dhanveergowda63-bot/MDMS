using System.ComponentModel.DataAnnotations;
using System.Globalization;
using System.Security.Cryptography;
using Mdms.Contracts.Alerts;
using Mdms.Contracts.Meters;
using Mdms.Contracts.Users;
using Mdms.Contracts.Zones;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.Services;
using Mdms.Web.Ui;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;

namespace Mdms.Web.Controllers;

[Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ManagementController(ZonesApiClient zones, MetersApiClient meters, UsersApiClient users,
    TimeProvider clock, IDataProtectionProvider dataProtection, AlertsApiClient alerts, ConsumptionCharts consumption) : Controller
{
    private const string ConfirmStatusView = "~/Views/Management/ConfirmStatus.cshtml";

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
            return AfterSave("/enterprise/zones");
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
            return AfterSave($"/enterprise/zones/{id}");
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
            return AfterSave("/enterprise/zones");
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
            return AfterSave($"/zone/users/{account.Id}");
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
            return AfterSave($"/{Workspace}/users/{id}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View("UserForm", request);
    }

    [Authorize(Policy = Policies.ZoneAdmin)]
    [HttpGet("/zone/meters/new")]
    public Task<IActionResult> NewMeter(CancellationToken ct) =>
        MeterForm(new MeterFormViewModel { InstalledOn = Today }, User.RequireZoneId(), null, ct);

    [Authorize(Policy = Policies.ZoneAdmin)]
    [HttpPost("/zone/meters/new")]
    public async Task<IActionResult> NewMeter(MeterFormViewModel form, CancellationToken ct)
    {
        int zoneId = User.RequireZoneId();
        ValidateMeter(form, creating: true);
        var receipt = dataProtection.CreateProtector("MeterCustomerReceipt", User.Id().ToString(CultureInfo.InvariantCulture),
            zoneId.ToString(CultureInfo.InvariantCulture)).ToTimeLimitedDataProtector();
        bool creatingCustomer = form.OwnerMode == "New" && string.IsNullOrEmpty(form.CustomerReceipt);
        if (!string.IsNullOrEmpty(form.CustomerReceipt))
        {
            try
            {
                int id = int.Parse(receipt.Unprotect(form.CustomerReceipt), CultureInfo.InvariantCulture);
                form.SavedCustomer = await users.GetAsync(id, ct);
                if (form.SavedCustomer is not { Role: Roles.Customer, Status: "Active" } customer || customer.ZoneId != zoneId)
                    ModelState.AddModelError("", "The saved customer is no longer available for assignment. Reopen Add meter to choose another customer.");
            }
            catch (Exception ex) when (ex is CryptographicException or ApiNotFoundException)
            {
                form.CustomerReceipt = null;
                form.OwnerMode = "Existing";
                ModelState.Remove(nameof(form.CustomerReceipt));
                ModelState.Remove(nameof(form.OwnerMode));
                ModelState.AddModelError("", "The customer confirmation expired or is no longer available. Select the saved account.");
            }
            catch (ApiException ex) when (CanShowWriteError(ex))
            {
                ModelState.AddModelError("", "Could not confirm the saved customer. Try again when the service is available.");
            }
        }
        else if (creatingCustomer)
        {
            form.Customer.Name = form.Customer.Name?.Trim() ?? "";
            form.Customer.Email = form.Customer.Email?.Trim() ?? "";
            form.Customer.Phone = form.Customer.Phone?.Trim() ?? "";
            TryValidateModel(form.Customer, nameof(form.Customer));
        }
        else if (form.OwnerMode != "Existing" || form.OwnerId is null or < 1)
        {
            ModelState.AddModelError(nameof(form.OwnerId), "Choose an active customer in this zone.");
        }

        if (!ModelState.IsValid) return await MeterForm(form, zoneId, null, ct);

        if (creatingCustomer)
        {
            try
            {
                var matches = await meters.ListAsync(new MeterListQuery { ZoneId = zoneId, Search = form.MeterNumber, PageSize = 100 }, ct);
                if (matches.Items.Any(m => string.Equals(m.MeterNumber, form.MeterNumber, StringComparison.OrdinalIgnoreCase)))
                {
                    ModelState.AddModelError(nameof(form.MeterNumber), "This meter number is already registered in your zone.");
                    return await MeterForm(form, zoneId, null, ct);
                }
                form.SavedCustomer = await users.CreateAsync(form.Customer, ct);
                form.CustomerReceipt = receipt.Protect(form.SavedCustomer.Id.ToString(CultureInfo.InvariantCulture), TimeSpan.FromHours(2));
                ModelState.Remove(nameof(form.CustomerReceipt));
            }
            catch (ApiValidationException ex) { ModelState.AddApiErrors(ex, nameof(form.Customer)); }
            catch (ApiConflictException ex)
            {
                ModelState.AddModelError("Customer.Email", $"{ex.Message} If this account belongs to your zone, choose Existing customer to assign it.");
            }
            catch (ApiException ex) when (CanShowWriteError(ex))
            {
                ModelState.AddModelError("", "Customer creation could not be confirmed. Check Customer Management for the email before trying again.");
            }
            if (!ModelState.IsValid) return await MeterForm(form, zoneId, null, ct);
        }

        try
        {
            var meter = await meters.CreateAsync(form.CreateRequest(form.SavedCustomer?.Id ?? form.OwnerId!.Value), ct);
            TempData["Toast"] = form.SavedCustomer is { } saved
                ? $"Meter {meter.MeterNumber} was added for {saved.Name}."
                : $"Meter {meter.MeterNumber} was added.";
            return AfterSave($"/zone/meters/{meter.Id}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError(nameof(form.MeterNumber), ex.Message); }
        catch (ApiException ex) when (CanShowWriteError(ex))
        {
            ModelState.AddModelError("", "Meter registration could not be confirmed. Search Meter Management for the meter number before retrying.");
        }
        if (form.SavedCustomer is not null)
            ModelState.AddModelError("", "The customer was saved. You can retry meter registration using that account.");
        return await MeterForm(form, zoneId, null, ct);
    }

    [HttpGet("/zone/meters/{id:int:min(1)}")]
    [HttpGet("/enterprise/meters/{id:int:min(1)}")]
    public async Task<IActionResult> MeterDetails(int id, string? range, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var meter = await meters.GetAsync(id, ct);
        if (!CanManageZone(meter.ZoneId)) return NotFound();

        var period = ConsumptionPeriod.Create(range, ConsumptionCharts.AnchorDay(meter.LastReadingAt));
        var owner = users.GetAsync(meter.OwnerId, ct);
        var related = meters.ListAsync(new MeterListQuery { ZoneId = meter.ZoneId, OwnerId = meter.OwnerId, PageSize = 20 }, ct);
        var meterAlerts = alerts.ListAsync(new AlertListQuery
        {
            ZoneId = meter.ZoneId, Search = meter.MeterNumber, Sort = "-createdAt", PageSize = 10
        }, ct);
        var usage = consumption.MeterAsync(meter.Id, period, ct);
        await Task.WhenAll(owner, related, meterAlerts, usage);
        return View(new ManagedMeterViewModel(Workspace, meter, await owner, (await related).Items,
            (await meterAlerts).Items.Where(a => a.MeterId == id).ToList(),
            new TimeChartViewModel("Consumption", $"Meter {meter.MeterNumber}", period, "bar",
                [new ChartSeries(meter.MeterNumber, await usage)])));
    }

    [HttpGet("/zone/meters/{id:int:min(1)}/edit")]
    [HttpGet("/enterprise/meters/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditMeter(int id, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var meter = await meters.GetAsync(id, ct);
        if (!CanManageZone(meter.ZoneId)) return NotFound();
        return await MeterForm(new MeterFormViewModel
        {
            OwnerId = meter.OwnerId, Address = meter.Address, TariffCategory = meter.TariffCategory, InstalledOn = meter.InstalledOn,
            Latitude = meter.Latitude, Longitude = meter.Longitude
        }, meter.ZoneId, meter, ct);
    }

    [HttpPost("/zone/meters/{id:int:min(1)}/edit")]
    [HttpPost("/enterprise/meters/{id:int:min(1)}/edit")]
    public async Task<IActionResult> EditMeter(int id, MeterFormViewModel form, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var meter = await meters.GetAsync(id, ct);
        if (!CanManageZone(meter.ZoneId)) return NotFound();
        ValidateMeter(form, creating: false);
        if (form.OwnerId is null or < 1) ModelState.AddModelError(nameof(form.OwnerId), "Choose a customer.");
        if (ModelState.IsValid)
        {
            try
            {
                await meters.UpdateAsync(id, form.UpdateRequest(), ct);
                TempData["Toast"] = "Meter details saved.";
                return AfterSave($"/{Workspace}/meters/{id}");
            }
            catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
            catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        }
        return await MeterForm(form, meter.ZoneId, meter, ct);
    }

    [HttpGet("/{workspace:regex(^(zone|enterprise)$)}/{entity:regex(^(zones|meters|users)$)}/status")]
    public async Task<IActionResult> ConfirmStatus(string entity, List<int> ids, string status, CancellationToken ct)
    {
        if (!AllowedWorkspace || entity == "zones" && !Enterprise) return Forbid();
        if (!ValidStatus(ids, status)) return BadRequest();
        return View(ConfirmStatusView, await StatusModel(entity, ids, status, ct));
    }

    [HttpPost("/{workspace:regex(^(zone|enterprise)$)}/{entity:regex(^(zones|meters|users)$)}/status")]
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
            return AfterSave($"/{Workspace}/{entity}");
        }
        catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
        catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        return View(ConfirmStatusView, await StatusModel(entity, ids, status, ct));
    }

    private IActionResult AfterSave(string destination) =>
        Request.Headers["X-MDMS-Dialog"] == "1" ? Json(new { location = destination }) : Redirect(destination);

    [HttpGet("/enterprise/alerts/{id:int:min(1)}/{transition:regex(^(acknowledge|resolve)$)}")]
    [HttpGet("/zone/alerts/{id:int:min(1)}/{transition:regex(^(acknowledge|resolve)$)}")]
    public async Task<IActionResult> ConfirmAlertAction(int id, string transition, string? returnUrl, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var alert = await alerts.GetAsync(id, ct);
        if (!CanManageZone(alert.ZoneId)) return NotFound();

        string destination = AlertReturnUrl(returnUrl);
        bool resolving = string.Equals(transition, "resolve", StringComparison.OrdinalIgnoreCase);
        if (!CanChangeAlert(alert, resolving))
            return AlertFeedback(destination, "The alert status has changed. Check the refreshed list.");

        return View("AlertAction", new AlertActionViewModel(alert, resolving, destination));
    }

    [HttpPost("/enterprise/alerts/{id:int:min(1)}/{transition:regex(^(acknowledge|resolve)$)}")]
    [HttpPost("/zone/alerts/{id:int:min(1)}/{transition:regex(^(acknowledge|resolve)$)}")]
    public async Task<IActionResult> ChangeAlertStatus(int id, string transition, string? note, string? returnUrl, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        string destination = AlertReturnUrl(returnUrl);
        bool resolving = string.Equals(transition, "resolve", StringComparison.OrdinalIgnoreCase);
        try
        {
            var alert = await alerts.GetAsync(id, ct);
            if (!CanManageZone(alert.ZoneId)) return NotFound();
            if (!CanChangeAlert(alert, resolving))
                return AlertFeedback(destination, "The alert status has changed. Check the refreshed list.");

            note = note?.Trim();
            if (resolving && string.IsNullOrEmpty(note))
                ModelState.AddModelError(nameof(AlertActionViewModel.Note), "Enter a resolution note.");
            else if (note?.Length > 500)
                ModelState.AddModelError(nameof(AlertActionViewModel.Note), "Enter a note of at most 500 characters.");

            var form = new AlertActionViewModel(alert, resolving, destination, note);
            if (!ModelState.IsValid) return View("AlertAction", form);

            try
            {
                if (resolving)
                    await alerts.ResolveAsync(id, new ResolveAlertRequest { Note = note }, ct);
                else
                    await alerts.AcknowledgeAsync(id, new AcknowledgeAlertRequest { Note = note }, ct);
            }
            catch (ApiValidationException error)
            {
                ModelState.AddApiErrors(error);
                return View("AlertAction", form);
            }

            return AlertFeedback(destination, resolving ? "Alert resolved." : "Alert acknowledged.", success: true);
        }
        catch (ApiNotFoundException)
        {
            return AlertFeedback(destination, "This alert is no longer available.");
        }
        catch (ApiConflictException)
        {
            return AlertFeedback(destination, "The alert status has changed. Check the refreshed list.");
        }
        catch (ApiForbiddenException)
        {
            return AfterSave(Url.Content("~/access-denied"));
        }
        catch (ApiException error) when (CanShowWriteError(error))
        {
            return AlertFeedback(destination, "The alert update could not be confirmed. Check its current status before retrying.");
        }
    }

    private static bool CanChangeAlert(AlertDto alert, bool resolving) =>
        alert.Status == "Open" || (resolving && alert.Status == "Acknowledged");

    private string AlertReturnUrl(string? returnUrl)
    {
        string list = Url.Content($"~/{Workspace}/alerts");
        return returnUrl is not null && Url.IsLocalUrl(returnUrl)
            && (returnUrl == list || returnUrl.StartsWith(list + "?", StringComparison.Ordinal))
            ? returnUrl
            : list;
    }

    private IActionResult AlertFeedback(string destination, string message, bool success = false)
    {
        TempData["Toast"] = message;
        TempData["ToastTone"] = success ? "success" : "error";
        return AfterSave(destination);
    }

    private DateOnly Today => DateOnly.FromDateTime(clock.GetUtcNow().ToOffset(TimeSpan.FromMinutes(330)).DateTime);

    private void ValidateMeter(MeterFormViewModel form, bool creating)
    {
        if (form.InstalledOn > Today)
            ModelState.AddModelError(nameof(form.InstalledOn), "Installation date cannot be in the future.");
        if (creating)
        {
            form.MeterNumber = form.MeterNumber?.Trim().ToUpperInvariant();
            var request = new CreateMeterRequest { MeterNumber = form.MeterNumber ?? "" };
            var results = new List<ValidationResult>();
            Validator.TryValidateProperty(request.MeterNumber, new ValidationContext(request) { MemberName = nameof(form.MeterNumber) }, results);
            foreach (var result in results) ModelState.AddModelError(nameof(form.MeterNumber), result.ErrorMessage!);
        }
        if ((creating || form.Longitude.HasValue) && !form.Latitude.HasValue && ModelState.GetFieldValidationState(nameof(form.Latitude)) != ModelValidationState.Invalid)
            ModelState.AddModelError(nameof(form.Latitude), "Enter the latitude.");
        if ((creating || form.Latitude.HasValue) && !form.Longitude.HasValue && ModelState.GetFieldValidationState(nameof(form.Longitude)) != ModelValidationState.Invalid)
            ModelState.AddModelError(nameof(form.Longitude), "Enter the longitude.");
    }

    private static bool CanShowWriteError(ApiException ex) => ex is not ApiUnauthorizedException and not ApiForbiddenException;

    private async Task<IActionResult> MeterForm(MeterFormViewModel form, int zoneId, MeterDto? meter, CancellationToken ct)
    {
        form.Meter = meter;
        try
        {
            form.Owners = await users.AllAsync(zoneId, Roles.Customer, "Active", ct);
        }
        catch (ApiException ex) when (CanShowWriteError(ex))
        {
            form.OwnerLoadError = "Customer options are unavailable. Reload the form to try again.";
        }
        if (meter is not null && !form.Owners.Any(o => o.Id == meter.OwnerId))
            form.Owners = [new UserDto { Id = meter.OwnerId, Name = meter.OwnerName }, .. form.Owners];
        try
        {
            var zone = await zones.GetAsync(zoneId, ct);
            form.ZoneLatitude = zone.Latitude;
            form.ZoneLongitude = zone.Longitude;
        }
        catch (ApiException ex) when (CanShowWriteError(ex)) { /* Manual coordinate entry is still available. */ }
        return View("MeterForm", form);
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
