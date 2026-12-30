using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace DafPms.Architecture;

internal static class LayerRules
{
    public static IEnumerable<string> Violations(string module, CSharpCompilation compilation)
    {
        foreach (var tree in compilation.SyntaxTrees)
        {
            var model = compilation.GetSemanticModel(tree);
            foreach (var declaration in tree.GetRoot().DescendantNodes().OfType<MemberDeclarationSyntax>())
            {
                if (declaration is not (BaseTypeDeclarationSyntax or DelegateDeclarationSyntax)
                    || declaration.Parent is BaseTypeDeclarationSyntax)
                {
                    continue;
                }

                var type = (INamedTypeSymbol)model.GetDeclaredSymbol(declaration)!;
                var ns = type.ContainingNamespace.ToDisplayString();
                var layer = Layer(module, ns);
                if (module.EndsWith(".Contracts", StringComparison.Ordinal) && layer != "Contracts")
                {
                    yield return $"{type} must be in the Contracts namespace.";
                    continue;
                }

                if (layer == "Registration")
                {
                    continue;
                }

                if (layer is null)
                {
                    yield return $"{type} must use a layer namespace under {module}.";
                    continue;
                }

                foreach (var (node, target) in Dependencies(model, declaration))
                {
                    if (!Allows(module, layer, target))
                    {
                        var line = node.GetLocation().GetLineSpan().StartLinePosition.Line + 1;
                        yield return $"{tree.FilePath}({line}): {type} in {layer} cannot depend on {target}.";
                    }
                }
            }
        }
    }

    private static IEnumerable<(SyntaxNode Node, string Namespace)> Dependencies(
        SemanticModel model, MemberDeclarationSyntax declaration)
    {
        // Include explicit imports even when unused. Global imports are checked at their use sites.
        foreach (var scope in declaration.Ancestors())
        {
            var imports = scope switch
            {
                CompilationUnitSyntax file => file.Usings,
                BaseNamespaceDeclarationSyntax block => block.Usings,
                _ => default
            };
            foreach (var directive in imports)
            {
                if (directive.GlobalKeyword.IsKind(SyntaxKind.GlobalKeyword) || directive.Name is null)
                {
                    continue;
                }

                var symbol = model.GetSymbolInfo(directive.Name).Symbol;
                var target = symbol is INamespaceSymbol ? symbol.ToDisplayString()
                    : symbol?.ContainingNamespace?.ToDisplayString() ?? directive.Name.ToString().Replace("global::", "");
                yield return (directive, target);
            }
        }

        foreach (var name in declaration.DescendantNodes().OfType<SimpleNameSyntax>())
        {
            var symbol = model.GetSymbolInfo(name).Symbol;
            if (symbol is null or INamespaceSymbol or ILocalSymbol or IParameterSymbol or ITypeParameterSymbol)
            {
                continue;
            }

            if (symbol.ContainingNamespace is { IsGlobalNamespace: false } space)
            {
                yield return (name, space.ToDisplayString());
            }
        }
    }

    private static string? Layer(string module, string ns)
    {
        var parts = ns.Split('.');
        var index = Array.IndexOf(parts, module.Split('.')[0]);
        if (index < 0)
        {
            return null;
        }

        if (index == parts.Length - 1)
        {
            return "Registration";
        }

        return parts[index + 1] switch
        {
            "Domain" or "Features" or "Endpoints" or "Data" or "Contracts" => parts[index + 1],
            _ => null
        };
    }

    private static bool Allows(string module, string source, string target)
    {
        static bool Under(string ns, string prefix) =>
            ns == prefix || ns.StartsWith(prefix + ".", StringComparison.Ordinal);

        var destination = Layer(module, target);
        if (destination is not null)
        {
            return source == destination || (source, destination) switch
            {
                ("Features", "Domain") => true,
                ("Data", "Domain" or "Features") => true,
                ("Endpoints", "Features") => true,
                ("Features" or "Data" or "Endpoints", "Contracts") => true,
                _ => false
            };
        }

        if (Under(target, "DafPms.Shared.Data"))
        {
            return source == "Data";
        }

        if (Under(target, "DafPms.Shared") || Under(target, "Shared"))
        {
            return true;
        }

        // An implementation can also be visible indirectly through a transitive reference.
        if (target.Split('.') is ["DafPms", "Modules", _, ..] other)
        {
            return source != "Domain" && other is [_, _, _, "Contracts", ..];
        }

        var ef = Under(target, "Microsoft.EntityFrameworkCore");
        var http = Under(target, "Microsoft.AspNetCore") || Under(target, "System.Net.Http");
        return source switch
        {
            "Domain" => Under(target, "System") && !http,
            "Features" => !ef && !http,
            "Data" => true,
            "Endpoints" => !ef,
            "Contracts" => !ef && !http,
            _ => false
        };
    }
}
