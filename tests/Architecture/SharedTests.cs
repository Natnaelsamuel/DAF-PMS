using System.Reflection;

namespace DafPms.Architecture;

public class SharedTests
{
    [Fact]
    public void SharedHasOnlyBaseLibraryDependencies()
    {
        var shared = Assembly.Load("Shared");
        Assert.All(shared.GetReferencedAssemblies(), reference =>
            Assert.StartsWith("System.", reference.Name, StringComparison.Ordinal));
    }
}
