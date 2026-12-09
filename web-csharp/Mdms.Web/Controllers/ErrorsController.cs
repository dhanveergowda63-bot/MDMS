using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace Mdms.Web.Controllers;

/// <summary>Utility pages: 404, 500, Maintenance and Access denied.</summary>
[AllowAnonymous]
public sealed class ErrorsController : Controller
{
    // Error middleware re-executes with the original HTTP method. These actions only render a view.
    [Route("/error/{code:int:range(400,599)}")]
    public IActionResult Status(int code)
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
    public IActionResult ServerError()
    {
        var result = View("ServerError");
        result.StatusCode = StatusCodes.Status500InternalServerError;
        return result;
    }

    [HttpGet("/not-found")]
    public IActionResult NotFoundPage() => View("NotFound");

    [HttpGet("/access-denied")]
    public IActionResult AccessDenied() => View("AccessDenied");

    [HttpGet("/maintenance")]
    public IActionResult Maintenance() => View("Maintenance");
}
