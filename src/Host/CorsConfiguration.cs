namespace DafPms.Host;

public static class CorsConfiguration
{
    public const string PolicyName = "StrictApi";

    public static void AddStrictCors(this IServiceCollection services, IConfiguration config)
    {
        var origins = (config.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
            .Select(origin => origin?.Trim() ?? "")
            .Where(IsValidOrigin)
            .Select(origin => new Uri(origin).GetLeftPart(UriPartial.Authority))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToArray();

        services.AddCors(options =>
        {
            options.AddPolicy(PolicyName, policy =>
            {
                if (origins.Length > 0)
                {
                    policy.WithOrigins(origins)
                        .WithMethods("GET", "POST", "PUT", "DELETE", "OPTIONS")
                        .WithHeaders("Authorization", "Content-Type")
                        .DisallowCredentials();
                }
                else
                {
                    policy.SetIsOriginAllowed(_ => false);
                }
            });
        });
    }

    public static bool IsValidOrigin(string origin)
    {
        if (string.IsNullOrWhiteSpace(origin) || origin.Contains('*'))
        {
            return false;
        }

        return Uri.TryCreate(origin, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && string.IsNullOrEmpty(uri.UserInfo)
            && !string.IsNullOrEmpty(uri.Host)
            && string.Equals(origin.TrimEnd('/'), uri.GetLeftPart(UriPartial.Authority),
                StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty(uri.Query)
            && string.IsNullOrEmpty(uri.Fragment)
            && uri.AbsolutePath == "/";
    }
}
