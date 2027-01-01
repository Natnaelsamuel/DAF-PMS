using System.Diagnostics;

namespace DafPms.Host;

internal static class RequestLogging
{
    public static IApplicationBuilder UseStructuredRequestLogging(this IApplicationBuilder app) =>
        app.Use(async (context, next) =>
        {
            var logger = context.RequestServices.GetRequiredService<ILoggerFactory>()
                .CreateLogger("DafPms.Host.Request");
            var start = Stopwatch.GetTimestamp();
            // Log the route template only. Raw paths can contain untrusted input or identifiers.
            var route = (context.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText ?? "unmatched";
            var traceId = Activity.Current?.Id ?? context.TraceIdentifier;

            try
            {
                await next();
            }
            finally
            {
                var elapsedMs = Math.Round(Stopwatch.GetElapsedTime(start).TotalMilliseconds, 1);
                logger.LogInformation(
                    "HTTP {Method} {Route} responded {StatusCode} in {ElapsedMs}ms (TraceId={TraceId})",
                    context.Request.Method, route, context.Response.StatusCode, elapsedMs, traceId);
            }
        });
}
