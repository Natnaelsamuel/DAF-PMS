namespace DafPms.Host;

internal static class SecurityHeaders
{
    public static IApplicationBuilder UseSecurityHeaders(this IApplicationBuilder app, IHostEnvironment env) =>
        app.Use(async (context, next) =>
        {
            var isSwagger = env.IsDevelopment()
                && context.Request.Path.StartsWithSegments("/swagger", StringComparison.OrdinalIgnoreCase);
            context.Response.OnStarting(() =>
            {
                var headers = context.Response.Headers;
                headers["X-Content-Type-Options"] = "nosniff";
                headers["X-Frame-Options"] = "DENY";
                headers["Referrer-Policy"] = "no-referrer";
                headers["Permissions-Policy"] = "camera=(), microphone=(), geolocation=()";
                if (!isSwagger)
                {
                    headers["Content-Security-Policy"] = "default-src 'none'; frame-ancestors 'none'";
                    headers.CacheControl = "no-store";
                }
                return Task.CompletedTask;
            });

            await next();
        });
}
