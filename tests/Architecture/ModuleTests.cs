using System.Diagnostics;
using System.Text.Json;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace DafPms.Architecture;

public class ModuleTests
{
    [Fact]
    public async Task ModulesRespectProjectAndLayerBoundaries()
    {
        var root = new DirectoryInfo(AppContext.BaseDirectory);
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "DAF-PMS.slnx")))
        {
            root = root.Parent;
        }

        Assert.NotNull(root);
        var modules = Path.Combine(root.FullName, "src", "Modules");
        var violations = new List<string>();
        foreach (var project in Directory.EnumerateFiles(modules, "*.csproj", SearchOption.AllDirectories))
        {
            var module = new FileInfo(project).Directory!.Name;
            var inputs = await ReadInputs(project, root.FullName);
            var items = inputs.GetProperty("Items");
            foreach (var reference in Paths(items, "ProjectReference"))
            {
                var path = Path.GetRelativePath(root.FullName, reference).Replace('\\', '/');
                if (!AllowedProject(path))
                {
                    violations.Add($"{module} cannot reference {path}. Use the module's Contracts project.");
                }
            }

            var properties = inputs.GetProperty("Properties");
            var defines = properties.GetProperty("DefineConstants").GetString()!;
            var options = new CSharpParseOptions(preprocessorSymbols: defines.Split(';', StringSplitOptions.RemoveEmptyEntries));
            var sources = Paths(items, "Compile").Select(path =>
                CSharpSyntaxTree.ParseText(File.ReadAllText(path), options, path));
            var references = Paths(items, "ReferencePath").Select(path => MetadataReference.CreateFromFile(path));
            var compilation = CSharpCompilation.Create(properties.GetProperty("AssemblyName").GetString()!,
                sources, references, new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));
            violations.AddRange(LayerRules.Violations(module, compilation));
            if (compilation.GetTypeByMetadataName("Microsoft.EntityFrameworkCore.DbContext") is not null)
            {
                OrganizationModelTests.CheckModule(compilation.AssemblyName!);
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations.Distinct()));
    }

    internal static bool AllowedProject(string relativePath)
    {
        if (relativePath is "src/Shared/Shared.csproj" or "src/Shared/Data/Shared.Data.csproj")
        {
            return true;
        }

        return relativePath.Split('/') is ["src", "Modules", var directory, var file]
            && directory.EndsWith(".Contracts", StringComparison.Ordinal)
            && file.EndsWith(".csproj", StringComparison.Ordinal);
    }

    // Evaluate imports, conditions, global usings and references with the same SDK as the build.
    private static async Task<JsonElement> ReadInputs(string project, string root)
    {
        var start = new ProcessStartInfo("dotnet")
        {
            WorkingDirectory = root,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false,
            ArgumentList =
            {
                "msbuild", project, "-nologo", "-target:ResolveReferences",
                "-property:BuildProjectReferences=false",
                "-getProperty:AssemblyName,DefineConstants", "-getItem:Compile,ProjectReference,ReferencePath"
            }
        };
        using var process = Process.Start(start)!;
        var cancellation = TestContext.Current.CancellationToken;
        var output = process.StandardOutput.ReadToEndAsync(cancellation);
        var errors = process.StandardError.ReadToEndAsync(cancellation);
        await process.WaitForExitAsync(cancellation);
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"Could not evaluate {project}. {await errors} {await output}");
        }

        return JsonSerializer.Deserialize<JsonElement>(await output);
    }

    private static IEnumerable<string> Paths(JsonElement items, string kind) =>
        items.GetProperty(kind).EnumerateArray().Select(item => item.GetProperty("FullPath").GetString()!);
}
