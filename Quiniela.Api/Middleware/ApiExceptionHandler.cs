using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Npgsql;

namespace Quiniela.Api.Middleware;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        var (statusCode, title) = exception switch
        {
            _ when IsPostgresUnavailable(exception) => (StatusCodes.Status503ServiceUnavailable, "PostgreSQL is unavailable"),
            ArgumentException => (StatusCodes.Status400BadRequest, "Invalid request"),
            DbUpdateException => (StatusCodes.Status409Conflict, "Data conflict"),
            _ => (0, null)
        };

        if (statusCode == 0)
        {
            return false;
        }

        logger.LogWarning(exception, "Request failed with {StatusCode}: {Title}", statusCode, title);
        httpContext.Response.StatusCode = statusCode;
        await httpContext.Response.WriteAsJsonAsync(new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = title,
            Instance = httpContext.Request.Path
        }, cancellationToken);

        return true;
    }

    private static bool IsPostgresUnavailable(Exception exception)
    {
        for (var current = exception; current is not null; current = current.InnerException)
        {
            if (current is PostgresException postgres)
            {
                return postgres.SqlState.StartsWith("08", StringComparison.Ordinal) ||
                    postgres.SqlState == PostgresErrorCodes.CannotConnectNow;
            }

            if (current is NpgsqlException)
            {
                return true;
            }
        }

        return false;
    }
}
