using System.ComponentModel.DataAnnotations;
using System.Threading.RateLimiting;
using DafPms.Modules.Platform.Contracts;
using DafPms.Modules.Platform.Data;
using DafPms.Modules.Platform.Endpoints;
using DafPms.Modules.Platform.Features;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace DafPms.Modules.Platform;

public static class PlatformRegistration
{
    public const string HealthPermission = Permissions.Health;

    public static void AddPlatform(this IServiceCollection services, IConfiguration config, IHostEnvironment env)
    {
        var settings = config.GetSection("SignIn").Get<SignInSettings>() ?? new SignInSettings();
        Validator.ValidateObject(settings, new ValidationContext(settings), validateAllProperties: true);
        services.AddSingleton(settings);
        services.AddSingleton(TimeProvider.System);
        services.AddDbContext<IdentityDatabase>(options => options.UseSqlServer(
            config.GetConnectionString("Platform") ??
                throw new InvalidOperationException("ConnectionStrings:Platform is required."),
            sql => sql.MigrationsHistoryTable("__EFMigrationsHistory", "platform")));

        services.AddIdentityCore<Account>(options =>
        {
            options.User.RequireUniqueEmail = true;
            options.SignIn.RequireConfirmedEmail = true;
            options.Password.RequiredLength = 12;
            options.Lockout.MaxFailedAccessAttempts = settings.LoginAttempts;
            options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(settings.LockoutMinutes);
        }).AddUserStore<AccountStore>().AddDefaultTokenProviders();

        services.AddSingleton(provider => new PasswordDecoy(
            new PasswordHasher<Account>(provider.GetRequiredService<IOptions<PasswordHasherOptions>>())));
        services.AddSingleton<ICodeDelivery>(new LocalCodes(env.IsDevelopment(),
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)));
        services.AddScoped<SignIn>();
        services.AddScoped<CompanyDatabases>();
        services.AddScoped<RoleAccess>();
        services.AddScoped<IRoleStore, RoleStore>();
        services.AddScoped<RoleManagement>();
        services.AddScoped<IOrganizationStore, OrganizationStore>();
        services.AddScoped<OrganizationManagement>();
        services.AddScoped<IOnboardingStore, OnboardingStore>();
        services.AddScoped<Onboarding>();
        services.AddScoped<IUserStore, UserStore>();
        services.AddScoped<UserManagement>();
        services.AddScoped<ISettingsStore, SettingsStore>();
        services.AddScoped<SettingsManagement>();
        services.AddScoped<AuditStore>();
        services.AddScoped<IAuditWriter>(provider => provider.GetRequiredService<AuditStore>());
        services.AddScoped<IAuditQueryStore>(provider => provider.GetRequiredService<AuditStore>());
        services.AddScoped<AuditManagement>();
        services.AddScoped<INumberingService, NumberingService>();
        services.AddScoped<OutboxService>();
        services.AddScoped<IOutboxWriter>(provider => provider.GetRequiredService<OutboxService>());
        services.AddScoped<IAccounts, Accounts>();
        services.AddScoped<Sessions>();
        services.AddScoped<ISessions>(provider => provider.GetRequiredService<Sessions>());

        services.AddAuthentication(SessionAuthentication.NameOfScheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthentication>(SessionAuthentication.NameOfScheme, null);
        var auth = services.AddAuthorizationBuilder();
        foreach (var permission in Permissions.All.Where(code => code != HealthPermission))
        {
            auth.AddPolicy(permission, policy =>
            {
                policy.RequireAuthenticatedUser().RequireClaim("permission", permission)
                    .RequireClaim("sid").RequireClaim(System.Security.Claims.ClaimTypes.NameIdentifier);
                if (Permissions.Company.Contains(permission))
                {
                    policy.RequireClaim("organization_id");
                }
                if (Permissions.Staff.Contains(permission))
                {
                    policy.RequireClaim("platform_staff", "true");
                }
            });
        }

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.AddPolicy("sign-in", context => RateLimitPartition.GetFixedWindowLimiter(
                context.Connection.RemoteIpAddress?.ToString() ?? "local",
                _ => new FixedWindowRateLimiterOptions
                {
                    PermitLimit = settings.RequestsPerMinute,
                    Window = TimeSpan.FromMinutes(1)
                }));
        });
    }

    public static void MapPlatform(this IEndpointRouteBuilder routes)
    {
        SignInRoutes.Map(routes);
        RoleRoutes.Map(routes);
        OrganizationRoutes.Map(routes);
        OnboardingRoutes.Map(routes);
        UserRoutes.Map(routes);
        SettingsRoutes.Map(routes);
        AuditRoutes.Map(routes);
    }

    public static async Task<bool> CheckReadinessAsync(this IServiceProvider services, CancellationToken ct)
    {
        try
        {
            var db = services.GetRequiredService<IdentityDatabase>();
            return await db.Database.CanConnectAsync(ct);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return false;
        }
    }

    public static async Task<bool> BootstrapAdministratorAsync(this IServiceProvider services,
        IConfiguration config, CancellationToken ct)
    {
        await using var scope = services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<SignIn>()
            .BootstrapAsync(config["Bootstrap:Email"], config["Bootstrap:Password"], ct);
    }
}
