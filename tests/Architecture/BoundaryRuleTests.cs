using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DafPms.Architecture;

// Keep the guardrails testable even before the first business module is added.
public class BoundaryRuleTests
{
    [Theory]
    [InlineData("src/Shared/Shared.csproj", true)]
    [InlineData("src/Shared/Data/Shared.Data.csproj", true)]
    [InlineData("src/Modules/Property.Contracts/Property.Contracts.csproj", true)]
    [InlineData("src/Modules/Property/Property.csproj", false)]
    [InlineData("src/Modules/Property/Property.Contracts.csproj", false)]
    [InlineData("src/Host/Host.csproj", false)]
    public void ProjectReferencesAreLimitedToSharedAndContracts(string path, bool expected)
    {
        Assert.Equal(expected, ModuleTests.AllowedProject(path));
    }

    [Theory]
    [InlineData("Domain", "Features", false)]
    [InlineData("Domain", "Data", false)]
    [InlineData("Features", "Domain", true)]
    [InlineData("Features", "Data", false)]
    [InlineData("Features", "Endpoints", false)]
    [InlineData("Data", "Features", true)]
    [InlineData("Data", "Domain", true)]
    [InlineData("Data", "Endpoints", false)]
    [InlineData("Endpoints", "Features", true)]
    [InlineData("Endpoints", "Domain", false)]
    [InlineData("Endpoints", "Data", false)]
    public void EnforcesLayerDirection(string source, string destination, bool allowed)
    {
        var violations = Analyze($$"""
            namespace DafPms.Modules.Sample.{{destination}}.Nested { public class Target { } }
            namespace DafPms.Modules.Sample.{{source}}
            {
                public class Consumer : global::DafPms.Modules.Sample.{{destination}}.Nested.Target { }
            }
            """);

        Assert.Equal(allowed, violations.Length == 0);
    }

    [Theory]
    [InlineData("Domain", "Microsoft.EntityFrameworkCore")]
    [InlineData("Domain", "DafPms.Shared.Data")]
    [InlineData("Features", "DafPms.Shared.Data")]
    [InlineData("Endpoints", "DafPms.Shared.Data")]
    [InlineData("Features", "Microsoft.EntityFrameworkCore")]
    [InlineData("Endpoints", "Microsoft.EntityFrameworkCore")]
    [InlineData("Domain", "Microsoft.AspNetCore.Http")]
    [InlineData("Features", "Microsoft.AspNetCore.Http")]
    [InlineData("Domain", "DafPms.Modules.Property.Contracts")]
    [InlineData("Features", "DafPms.Modules.Property.Domain")]
    [InlineData("Data", "DafPms.Modules.Property.Data")]
    public void ResolvesGlobalAliases(string source, string target)
    {
        var violations = Analyze($$"""
            global using Other = global::{{target}}.Example;
            namespace DafPms.Modules.Sample.{{source}};
            public class Consumer : Other { }
            """, $"namespace {target} {{ public class Example {{ }} }}");

        Assert.Contains(violations, violation => violation.Contains(target, StringComparison.Ordinal));
    }

    [Fact]
    public void DataCanConsumeAnotherModulesContract()
    {
        Assert.Empty(Analyze("""
            using DafPms.Modules.Property.Contracts;
            namespace DafPms.Modules.Sample.Data;
            public class Adapter : IPropertyQuery { }
            """, "namespace DafPms.Modules.Property.Contracts { public interface IPropertyQuery { } }"));
    }

    [Fact]
    public void IgnoresCommentsAndStringLiterals()
    {
        Assert.Empty(Analyze("""
            namespace DafPms.Modules.Sample.Domain;
            // using Microsoft.EntityFrameworkCore;
            public class Entity { public string Label => "DafPms.Modules.Sample.Data"; }
            """));
    }

    private static string[] Analyze(string source, string? externalSource = null)
    {
        var options = new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary);
        var runtime = MetadataReference.CreateFromFile(typeof(object).Assembly.Location);
        var compilation = CSharpCompilation.Create("Sample", [CSharpSyntaxTree.ParseText(source)],
            [runtime], options);
        if (externalSource is not null)
        {
            var external = CSharpCompilation.Create("External", [CSharpSyntaxTree.ParseText(externalSource)],
                [runtime], options);
            compilation = compilation.AddReferences(external.ToMetadataReference());
        }

        Assert.DoesNotContain(compilation.GetDiagnostics(), d => d.Severity == DiagnosticSeverity.Error);
        return LayerRules.Violations("Sample", compilation).ToArray();
    }
}
