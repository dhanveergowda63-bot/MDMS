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
        var result = code switch
        {
            403 => View("AccessDenied"),
            404 => View("NotFound"),
            500 => View("ServerError"),
            503 => View("ApiUnavailable"),
            _ => View("Status", code),
        };
        result.StatusCode = code;
        return result;
    }

    [Route("/error")]
    public IActionResult ServerError() => View("ServerError");

    [HttpGet("/not-found")]
    public IActionResult NotFoundPage() => View("NotFound");

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View("AccessDenied");

    [HttpGet("/maintenance")]
    public IActionResult Maintenance() => View("Maintenance");
}
