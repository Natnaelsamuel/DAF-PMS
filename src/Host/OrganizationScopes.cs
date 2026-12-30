using DafPms.Shared;

namespace DafPms.Host;

public static class OrganizationScopes
{
    public static IServiceCollection AddOrganizationScopes(this IServiceCollection services)
    {
        services.AddScoped<OrganizationContext>();
        services.AddScoped<ICurrentContext>(provider => provider.GetRequiredService<OrganizationContext>());
        services.AddSingleton<OrganizationJobRunner>();
        return services;
    }

    public static IApplicationBuilder UseOrganizationScope(this IApplicationBuilder app) =>
        app.Use((context, next) =>
        {
            var scope = context.RequestServices.GetRequiredService<OrganizationContext>();
            scope.InitializeRequest(context.User);
            return next(context);
        });
}
