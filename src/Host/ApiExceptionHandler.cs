using System.Data.Common;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.EntityFrameworkCore;

namespace DafPms.Host;

internal sealed class ApiExceptionHandler(ILogger<ApiExceptionHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        // A database outage can happen while authenticating a readiness request, before its endpoint runs.
        var status = exception switch
        {
            DbUpdateConcurrencyException => StatusCodes.Status409Conflict,
            Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 } => StatusCodes.Status409Conflict,
            DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 } }
                => StatusCodes.Status409Conflict,
            DbException or TimeoutException => StatusCodes.Status503ServiceUnavailable,
            _ => StatusCodes.Status500InternalServerError
        };
        // Provider exceptions can include parameter values or connection details.
        logger.LogError("Request failed with {ErrorType} and status {StatusCode}", exception.GetType().Name, status);
        await Results.Problem(statusCode: status).ExecuteAsync(context);
        return true;
    }
}
