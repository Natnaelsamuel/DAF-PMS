namespace DafPms.Host;

// Each invocation starts a fresh DI scope, even if it was queued by a signed-in user.
public sealed class OrganizationJobRunner(IServiceScopeFactory scopes)
{
    public async Task RunAsync(
        Guid organizationId,
        Func<IServiceProvider, CancellationToken, Task> job,
        CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        scope.ServiceProvider.GetRequiredService<OrganizationContext>().InitializeJob(organizationId);
        await job(scope.ServiceProvider, cancellationToken);
    }
}
