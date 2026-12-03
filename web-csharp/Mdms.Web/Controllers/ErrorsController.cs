using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>Utility pages: 404, 500, Maintenance and Access denied.</summary>
[AllowAnonymous]
public sealed class ErrorsController : Controller
{
    [HttpGet("/error/{code:int}")]
    public IActionResult Status(int code) => code switch
    {
        404 => View("NotFound"),
        403 => View("AccessDenied"),
        _ => View("ServerError"),
    };

    [HttpGet("/error")]
    public IActionResult ServerError() => View("ServerError");

    [HttpGet("/not-found")]
    public IActionResult NotFoundPage() => View("NotFound");

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View("AccessDenied");

    [HttpGet("/maintenance")]
    public IActionResult Maintenance() => View("Maintenance");
}
