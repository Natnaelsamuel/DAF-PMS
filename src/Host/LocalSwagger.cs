using System.Text.Json.Nodes;
using Microsoft.AspNetCore.Authorization;
using Microsoft.OpenApi;
using Swashbuckle.AspNetCore.SwaggerGen;

namespace DafPms.Host;

internal static class LocalSwagger
{
    private const string Bearer = "Bearer";

    public static void AddLocalSwagger(this IServiceCollection services)
    {
        services.AddEndpointsApiExplorer();
        services.AddSwaggerGen(options =>
        {
            options.SwaggerDoc("v1", new OpenApiInfo
            {
                Title = "DAF-PMS API",
                Version = "v1",
                Description = "Local development. Use **Try it out** to send requests to your local database. " +
                    "Verification and reset codes are in `%LOCALAPPDATA%\\DAF-PMS\\pickup`."
            });
            options.AddSecurityDefinition(Bearer, new OpenApiSecurityScheme
            {
                Type = SecuritySchemeType.Http,
                Scheme = "bearer",
                Description = "Paste only the accessToken from login or refresh. Swagger adds the Bearer prefix."
            });
            options.OperationFilter<OperationDetails>();
        });
    }

    private sealed class OperationDetails : IOperationFilter
    {
        public void Apply(OpenApiOperation operation, OperationFilterContext context)
        {
            // A generated sample UUID would select an invalid membership on first sign-in.
            if (context.ApiDescription.RelativePath == "api/v1/auth/login" &&
                operation.RequestBody?.Content?["application/json"] is OpenApiMediaType json)
            {
                json.Example = new JsonObject { ["email"] = "", ["password"] = "" };
            }

            var metadata = context.ApiDescription.ActionDescriptor.EndpointMetadata;
            if (metadata.OfType<IAllowAnonymous>().Any())
            {
                return;
            }

            operation.Security = [new OpenApiSecurityRequirement
            {
                [new OpenApiSecuritySchemeReference(Bearer, context.Document)] = []
            }];
            operation.Responses ??= new OpenApiResponses();
            operation.Responses.TryAdd("401", new OpenApiResponse { Description = "Sign-in required" });
            operation.Responses.TryAdd("403", new OpenApiResponse { Description = "Permission denied" });
        }
    }
}
