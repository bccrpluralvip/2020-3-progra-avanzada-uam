using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace Quiniela.Mvc.Services;

internal sealed class ApiConnectionExceptionFilter(ILogger<ApiConnectionExceptionFilter> logger) : IExceptionFilter
{
    public void OnException(ExceptionContext context)
    {
        if (context.Exception is not ApiConnectionException exception)
        {
            return;
        }

        logger.LogWarning(exception, "Quiniela API request failed for {Path}", context.HttpContext.Request.Path);
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        var accepts = context.HttpContext.Request.GetTypedHeaders().Accept;
        if (accepts?.Any(type => type.MediaType.Value is "application/json" or "application/problem+json") == true)
        {
            context.Result = new ObjectResult(new ProblemDetails
            {
                Status = exception.StatusCode,
                Title = "Quiniela API unavailable",
                Detail = exception.Message
            })
            {
                StatusCode = exception.StatusCode,
                ContentTypes = { "application/problem+json" }
            };
        }
        else
        {
            context.Result = new ViewResult
            {
                ViewName = "ApiUnavailable",
                StatusCode = exception.StatusCode,
                ViewData = new ViewDataDictionary<string>(new EmptyModelMetadataProvider(), context.ModelState)
                {
                    Model = exception.Message
                }
            };
        }

        context.ExceptionHandled = true;
    }
}
