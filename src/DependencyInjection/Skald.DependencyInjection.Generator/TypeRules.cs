using Microsoft.CodeAnalysis;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// Properties of types that decide whether and how generated code can use them.
/// </summary>
internal static class TypeRules
{
    /// <summary>
    /// Whether the compiler already reports an error for the type, for example because it does not exist.
    /// </summary>
    public static bool ContainsError(ITypeSymbol type)
    {
        return GetParts(type).Any(static part => part.TypeKind == TypeKind.Error || part is INamedTypeSymbol { IsUnboundGenericType: true });
    }

    /// <summary>
    /// Returns why a generated file cannot refer to the type by name, or null if it can.
    /// </summary>
    public static string? GetNamingObstacle(ITypeSymbol type, Compilation compilation)
    {
        foreach (var part in GetParts(type))
        {
            if (part.TypeKind is TypeKind.Pointer or TypeKind.FunctionPointer)
            {
                return "pointers would require unsafe generated code";
            }

            if (part is INamedTypeSymbol { IsFileLocal: true })
            {
                return "a file-local type is not visible to generated code";
            }

            // Generated code names types through global::, which excludes references that only have other aliases.
            if (part.ContainingAssembly is { } assembly
                && compilation.GetMetadataReference(assembly) is { Properties.Aliases: { IsEmpty: false } aliases }
                && !aliases.Contains(MetadataReferenceProperties.GlobalAlias))
            {
                return "its assembly is only referenced through an extern alias";
            }
        }

        return null;
    }

    /// <summary>
    /// Returns the visibility of the type including its containing types and type arguments: Public, Internal, or
    /// Private for anything narrower than the assembly.
    /// </summary>
    public static Accessibility GetEffectiveAccessibility(ITypeSymbol type)
    {
        var result = Accessibility.Public;
        foreach (var part in GetParts(type))
        {
            switch (part.DeclaredAccessibility)
            {
                case Accessibility.Public:
                case Accessibility.NotApplicable:
                    break;
                case Accessibility.Internal:
                case Accessibility.ProtectedOrInternal:
                    result = Accessibility.Internal;
                    break;
                default:
                    return Accessibility.Private;
            }
        }

        return result;
    }

    /// <summary>
    /// Whether the compiler would report a nullability warning for passing the provided type as the required type.
    /// Expects types that are equal except for nullable annotations.
    /// </summary>
    public static bool HasNullabilityMismatch(ITypeSymbol provided, ITypeSymbol required)
    {
        if (provided.NullableAnnotation == NullableAnnotation.Annotated && required.NullableAnnotation == NullableAnnotation.NotAnnotated)
        {
            return true;
        }

        // Arrays are covariant.
        if (provided is IArrayTypeSymbol providedArray && required is IArrayTypeSymbol requiredArray)
        {
            return HasNullabilityMismatch(providedArray.ElementType, requiredArray.ElementType);
        }

        if (provided is not INamedTypeSymbol providedNamed || required is not INamedTypeSymbol requiredNamed)
        {
            return false;
        }

        // Tuples convert element by element, also within Nullable<T>.
        var isConvertedByElement = providedNamed.IsTupleType || providedNamed.OriginalDefinition.SpecialType == SpecialType.System_Nullable_T;
        for (var index = 0; index < providedNamed.TypeArguments.Length; index++)
        {
            var providedArgument = providedNamed.TypeArguments[index];
            var requiredArgument = requiredNamed.TypeArguments[index];
            var variance = isConvertedByElement ? VarianceKind.Out : providedNamed.TypeParameters[index].Variance;
            if (variance != VarianceKind.In && HasNullabilityMismatch(providedArgument, requiredArgument)
                || variance != VarianceKind.Out && HasNullabilityMismatch(requiredArgument, providedArgument))
            {
                return true;
            }
        }

        // The containing type can be generic too, and is always invariant.
        return providedNamed.ContainingType is { } providedContainer
               && requiredNamed.ContainingType is { } requiredContainer
               && (HasNullabilityMismatch(providedContainer, requiredContainer) || HasNullabilityMismatch(requiredContainer, providedContainer));
    }

    /// <summary>
    /// Enumerates the type, its containing types, and the parts of its type arguments and elements.
    /// </summary>
    private static IEnumerable<ITypeSymbol> GetParts(ITypeSymbol type)
    {
        for (var current = type; current is not null; current = current.ContainingType)
        {
            yield return current;
            IEnumerable<ITypeSymbol> components = current switch
            {
                INamedTypeSymbol named => named.TypeArguments,
                IArrayTypeSymbol array => [array.ElementType],
                IPointerTypeSymbol pointer => [pointer.PointedAtType],
                _ => []
            };
            foreach (var part in components.SelectMany(GetParts))
            {
                yield return part;
            }
        }
    }
}
