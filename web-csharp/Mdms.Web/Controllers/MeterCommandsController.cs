using Mdms.Contracts.MeterCommands;
using Mdms.Contracts.Meters;
using Mdms.Web.Infrastructure;
using Mdms.Web.Infrastructure.Auth;
using Mdms.Web.Services.ApiClient;
using Mdms.Web.ViewModels.Shared;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// Bulk meter commands (Ping, Latest reading) for Enterprise and Zone admins.
[Authorize(Roles = Roles.Enterprise + "," + Roles.ZoneAdmin)]
[AutoValidateAntiforgeryToken]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class MeterCommandsController(MeterCommandsApiClient commands, MetersApiClient meters) : Controller
{
    private const int PageSize = 50;

    private bool Enterprise => Request.Path.StartsWithSegments("/enterprise");
    private string Workspace => Enterprise ? "enterprise" : "zone";
    private bool AllowedWorkspace => User.IsInRole(Enterprise ? Roles.Enterprise : Roles.ZoneAdmin);

    [HttpGet("/enterprise/meter-commands")]
    [HttpGet("/zone/meter-commands")]
    public async Task<IActionResult> New(string? search, int page = 1, CancellationToken ct = default)
    {
        if (!AllowedWorkspace) return Forbid();
        var request = new CreateBulkCommandRequest { CommandType = "Ping" };
        return View("New", await FormAsync(request, search, page, ct));
    }

    [HttpPost("/enterprise/meter-commands")]
    [HttpPost("/zone/meter-commands")]
    public async Task<IActionResult> New(CreateBulkCommandRequest request, string? search, int page = 1,
        CancellationToken ct = default)
    {
        if (!AllowedWorkspace) return Forbid();
        if (ModelState.IsValid)
        {
            try
            {
                var created = await commands.CreateAsync(request, ct);
                TempData["Toast"] = $"Command sent to {created.Total} meter(s).";
                return Redirect($"/{Workspace}/meter-commands/{created.Id}");
            }
            catch (ApiValidationException ex) { ModelState.AddApiErrors(ex); }
            catch (ApiConflictException ex) { ModelState.AddModelError("", ex.Message); }
        }
        return View("New", await FormAsync(request, search, page, ct));
    }

    [HttpGet("/enterprise/meter-commands/{id:int:min(1)}")]
    [HttpGet("/zone/meter-commands/{id:int:min(1)}")]
    public async Task<IActionResult> Status(int id, CancellationToken ct)
    {
        if (!AllowedWorkspace) return Forbid();
        var summary = commands.GetAsync(id, ct);
        var rows = commands.CommandsAsync(id, ct);
        await Task.WhenAll(summary, rows);
        return View(new MeterCommandStatusViewModel(Workspace, summary.Result, rows.Result));
    }

    // A zone admin only sees their own zone; the API checks it again on submit.
    private async Task<MeterCommandFormViewModel> FormAsync(CreateBulkCommandRequest request, string? search, int page,
        CancellationToken ct)
    {
        var list = await meters.ListAsync(new MeterListQuery
        {
            ZoneId = Enterprise ? null : User.RequireZoneId(),
            Status = "Active",
            Search = search,
            Page = Math.Max(page, 1),
            PageSize = PageSize,
            Sort = "meterNumber",
        }, ct);
        return new MeterCommandFormViewModel(Workspace, list, search, request);
    }
}
