using Microsoft.CodeAnalysis;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// The public services that a container or module provides to its children or importers.
/// </summary>
/// <param name="services">The service types and the names of their properties, in declaration order.</param>
/// <param name="isValid">False if the declaration has errors, which are reported there.</param>
internal sealed class ServiceSurface(IReadOnlyList<KeyValuePair<string, ITypeSymbol>> services, bool isValid)
{
    public bool IsValid
    {
        get;
    } = isValid;

    public IReadOnlyList<KeyValuePair<string, ITypeSymbol>> Services
    {
        get;
    } = services;

    /// <summary>
    /// Reads the generated properties of a type in another assembly. Its registration attributes do not suffice: they
    /// name neither the services inherited from a parent nor, if the constructor is internal, the parent itself.
    /// </summary>
    public static ServiceSurface FromMetadata(INamedTypeSymbol type, KnownTypes knownTypes)
    {
        var services = type.GetMembers()
            .OfType<IPropertySymbol>()
            .Where(property => knownTypes.IsGeneratedService(property) && IsPublicService(property))
            .Select(property => new KeyValuePair<string, ITypeSymbol>(property.Name, property.Type))
            .ToArray();
        return new ServiceSurface(services, true);
    }

    /// <summary>
    /// Selects the public services of an analyzed graph. The generated properties of a type in the current compilation
    /// are not visible to the generator.
    /// </summary>
    public static ServiceSurface FromGraph(IEnumerable<Registration> registrations, bool isValid)
    {
        var services = registrations
            .Where(registration => registration is { IsPublic: true, PropertyName: not null })
            .Select(registration => new KeyValuePair<string, ITypeSymbol>(registration.PropertyName!, registration.ServiceType))
            .ToArray();
        return new ServiceSurface(services, isValid);
    }

    /// <summary>
    /// Whether the property has the form that the generator produces for a public service. The attribute alone does not
    /// prove it: another assembly can contain it on any property, and can make its internal members accessible.
    /// </summary>
    private static bool IsPublicService(IPropertySymbol property)
    {
        return property is { DeclaredAccessibility: Accessibility.Public, IsStatic: false, IsIndexer: false, GetMethod.DeclaredAccessibility: Accessibility.Public }
               && TypeRules.GetEffectiveAccessibility(property.Type) == Accessibility.Public;
    }
}
