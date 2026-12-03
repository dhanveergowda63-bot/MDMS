using Mdms.Web.Services.ApiClient;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Mdms.Web.Infrastructure;

/// <summary>
/// Turns API failures into friendly pages instead of a stack trace:
/// API down -> "Service unavailable", missing record -> 404, other errors -> 500.
/// </summary>
public sealed class ApiExceptionFilter(IModelMetadataProvider metadata) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ApiException api) return;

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
