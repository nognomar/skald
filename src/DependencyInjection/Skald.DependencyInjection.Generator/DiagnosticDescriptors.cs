using Microsoft.CodeAnalysis;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// Every diagnostic is an error that cannot be suppressed, because the generated constructor of an invalid container
/// does not build a graph.
/// </summary>
internal static class DiagnosticDescriptors
{
    public static readonly DiagnosticDescriptor UnsupportedContainer = Create(
        "SKDI001", "Unsupported container declaration", "Container '{0}' {1}");

    public static readonly DiagnosticDescriptor InvalidContainerConstructor = Create(
        "SKDI002", "Invalid container constructor", "Container '{0}' {1}");

    public static readonly DiagnosticDescriptor RegistrationOutsideContainer = Create(
        "SKDI003", "Registration outside a container", "'{0}' has service registrations but implements neither IApplicationContainer nor IApplicationContainerModule");

    public static readonly DiagnosticDescriptor UnsupportedComposition = Create(
        "SKDI004", "Unsupported container composition", "{0}");

    public static readonly DiagnosticDescriptor DuplicateService = Create(
        "SKDI005", "Duplicate service", "Service '{0}' is provided more than once; each type can come from only one registration, imported module, parent container or constructor input");

    public static readonly DiagnosticDescriptor MissingDependency = Create(
        "SKDI006", "Missing dependency", "'{0}' requires '{1}' for constructor parameter '{2}', but no registration, constructor input, or public service of an imported module or the parent container has this exact type");

    public static readonly DiagnosticDescriptor MissingAliasTarget = Create(
        "SKDI007", "Missing alias target", "Alias '{0}' refers to '{1}', which {2}");

    public static readonly DiagnosticDescriptor DependencyCycle = Create(
        "SKDI008", "Dependency cycle", "Services depend on each other in a cycle: {0}");

    public static readonly DiagnosticDescriptor NoAccessibleConstructor = Create(
        "SKDI009", "No accessible constructor", "'{0}' has no constructor accessible to the container");

    public static readonly DiagnosticDescriptor AmbiguousConstructor = Create(
        "SKDI010", "Ambiguous constructor", "'{0}' has {1} constructors accessible to the container; exactly one is required");

    public static readonly DiagnosticDescriptor UnsupportedConstructor = Create(
        "SKDI011", "Unsupported constructor", "The constructor of '{0}' {1}");

    public static readonly DiagnosticDescriptor UnsupportedType = Create(
        "SKDI012", "Unsupported type", "'{0}' cannot be registered: {1}");

    public static readonly DiagnosticDescriptor PropertyNameCollision = Create(
        "SKDI013", "Service property name collision", "The property '{0}' generated for service '{1}' conflicts with {2}; set the name argument of a registration attribute to choose another name");

    public static readonly DiagnosticDescriptor AsyncOnlyDisposal = Create(
        "SKDI014", "Asynchronous disposal is not supported", "'{0}' implements IAsyncDisposable but not IDisposable; the container disposes its services synchronously and cannot release it");

    public static readonly DiagnosticDescriptor NullabilityMismatch = Create(
        "SKDI015", "Nullability mismatch", "'{0}' requires '{1}' for constructor parameter '{2}', but the container provides '{3}'");

    public static readonly DiagnosticDescriptor DynamicDependency = Create(
        "SKDI016", "Dynamic dependency", "'{0}' declares constructor parameter '{1}' as dynamic, which would bind the constructor at runtime; use object or a specific type");

    public static readonly DiagnosticDescriptor InvalidPropertyName = Create(
        "SKDI017", "Invalid service property name", "'{0}' is not a valid name for the property of service '{1}'");

    private static DiagnosticDescriptor Create(string id, string title, string messageFormat)
    {
        return new DiagnosticDescriptor(id, title, messageFormat, "Skald.DependencyInjection", DiagnosticSeverity.Error, true, customTags: WellKnownDiagnosticTags.NotConfigurable);
    }
}
