using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>Utility pages: 404, 500, Maintenance and Access denied.</summary>
[AllowAnonymous]
public sealed class ErrorsController : Controller
{
    // Route, not HttpGet: a failed POST is re-executed here as a POST too (it showed 405).
    [Route("/error/{code:int}")]
    public IActionResult Status(int code) => code switch
    {
        404 => View("NotFound"),
        403 => View("AccessDenied"),
        _ => View("ServerError"),
    };

    [Route("/error")]
    public IActionResult ServerError() => View("ServerError");

    [HttpGet("/not-found")]
    public IActionResult NotFoundPage() => View("NotFound");

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View("AccessDenied");

    [HttpGet("/maintenance")]
    public IActionResult Maintenance() => View("Maintenance");
}
