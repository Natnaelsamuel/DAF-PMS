using System.Security.Claims;
using DafPms.Host;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.DependencyInjection;

namespace DafPms.Unit;

public class HealthAccessTests
{
    [Theory]
    [InlineData(null, "platform.health.read", false)]
    [InlineData("unit", "platform.health.write", false)]
    [InlineData("unit", "platform.health.read", true)]
    public async Task HealthRequiresAnAuthenticatedReader(
        string? authenticationType, string permission, bool expected)
    {
        using var services = new ServiceCollection().AddLogging().AddAuthorizationCore()
            .BuildServiceProvider();
        var authorization = services.GetRequiredService<IAuthorizationService>();
        var user = new ClaimsPrincipal(new ClaimsIdentity(
            [new Claim("permission", permission)], authenticationType));

        var result = await authorization.AuthorizeAsync(user, null, HealthAccess.Policy);

        Assert.Equal(expected, result.Succeeded);
    }
}
