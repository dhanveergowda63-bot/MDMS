using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Mdms.Web.Infrastructure;

/// <summary>
/// Turns API failures into friendly pages instead of a stack trace:
/// token expired -> log in again, wrong role -> "Access denied",
/// API down -> "Service unavailable", missing record -> 404, other errors -> 500.
/// </summary>
public sealed class ApiExceptionFilter(IModelMetadataProvider metadata) : IAsyncExceptionFilter
{
    public async Task OnExceptionAsync(ExceptionContext context)
    {
        if (context.Exception is not ApiException api) return;

        bool background = context.HttpContext.GetEndpoint()?.Metadata.GetMetadata<DashboardRefreshAttribute>() is not null;
        if (background)
        {
            if (api is ApiUnauthorizedException)
                await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);

            context.Result = new ObjectResult(new ProblemDetails { Status = api.StatusCode })
            {
                StatusCode = api.StatusCode
            };
            context.ExceptionHandled = true;
            return;
        }

        if (api is ApiUnauthorizedException)
        {
            // The API token expired (or was never there): sign out and come back here after logging in.
            await context.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            var request = context.HttpContext.Request;
            string back = request.Method == HttpMethods.Get ? request.Path + request.QueryString : "/";
            context.Result = new RedirectResult("/login?returnUrl=" + Uri.EscapeDataString(back));
            context.ExceptionHandled = true;
            return;
        }
        if (api is ApiForbiddenException)
        {
            context.Result = new RedirectResult("/access-denied");
            context.ExceptionHandled = true;
            return;
        }

        (string view, int status) = api switch
        {
            ApiUnavailableException => ("~/Views/Errors/ApiUnavailable.cshtml", StatusCodes.Status503ServiceUnavailable),
            ApiNotFoundException => ("~/Views/Errors/NotFound.cshtml", StatusCodes.Status404NotFound),
            _ => ("~/Views/Errors/ServerError.cshtml", StatusCodes.Status500InternalServerError),
        };

        context.Result = new ViewResult
        {
            ViewName = view,
            StatusCode = status,
            ViewData = new ViewDataDictionary(metadata, new ModelStateDictionary()),
        };
        context.ExceptionHandled = true;
    }
}
