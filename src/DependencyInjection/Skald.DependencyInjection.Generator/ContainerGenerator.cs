using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// Implements the partial classes marked with <c>IApplicationContainer</c> or <c>IApplicationContainerModule</c>.
/// </summary>
[Generator(LanguageNames.CSharp)]
public sealed class ContainerGenerator : IIncrementalGenerator
{
    public void Initialize(IncrementalGeneratorInitializationContext context)
    {
        // The result holds only text and positions. Symbols would keep old compilations alive and never compare equal.
        var containers = context.SyntaxProvider
            .CreateSyntaxProvider(static (node, _) => IsCandidate(node), Generate)
            .Where(static container => container is not null)
            .WithTrackingName("Containers");

        context.RegisterSourceOutput(containers, static (production, container) =>
        {
            foreach (var diagnostic in container!.Diagnostics)
            {
                production.ReportDiagnostic(diagnostic.ToDiagnostic());
            }

            if (container.Source is not null)
            {
                production.AddSource(container.HintName, container.Source);
            }
        });
    }

    private static bool IsCandidate(SyntaxNode node)
    {
        return node is TypeDeclarationSyntax type and (ClassDeclarationSyntax or StructDeclarationSyntax or RecordDeclarationSyntax)
               && (type.BaseList is not null || type.AttributeLists.Count > 0);
    }

    private static GeneratedContainer? Generate(GeneratorSyntaxContext context, CancellationToken cancellationToken)
    {
        if (context.SemanticModel.GetDeclaredSymbol(context.Node, cancellationToken) is not INamedTypeSymbol type
            || KnownTypes.TryCreate(context.SemanticModel.Compilation) is not { } knownTypes)
        {
            return null;
        }

        // A partial class can have several candidate declarations; only the first one produces the result.
        var firstCandidate = type.DeclaringSyntaxReferences
            .Select(reference => reference.GetSyntax(cancellationToken))
            .First(IsCandidate);
        if (firstCandidate != context.Node)
        {
            return null;
        }

        return new ContainerAnalyzer(context.SemanticModel.Compilation, knownTypes, type, cancellationToken).Analyze();
    }
}
