using Microsoft.CodeAnalysis;

namespace Skald.DependencyInjection.Generator;

internal enum RegistrationKind
{
    Singleton,
    Factory,
    Alias,

    /// <summary>
    /// An imported module, which is constructed and owned but is not a service.
    /// </summary>
    Module,

    /// <summary>
    /// A public service of an imported module.
    /// </summary>
    ModuleService,

    /// <summary>
    /// A public service of the parent container.
    /// </summary>
    ParentService
}

/// <summary>
/// A node of the graph and the results of analyzing it: a registration, an imported module, or a service of an imported
/// module or the parent container.
/// </summary>
internal sealed class Registration(RegistrationKind kind, ITypeSymbol serviceType, ITypeSymbol targetType, string? explicitName, Location location)
{
    /// <summary>
    /// What the container passes for each parameter of <see cref="Constructor"/>.
    /// </summary>
    public List<Argument> Arguments
    {
        get;
    } = [];

    /// <summary>
    /// The registration an alias refers to, possibly another alias.
    /// </summary>
    public Registration? AliasTarget
    {
        get;
        set;
    }

    /// <summary>
    /// The constructor of the implementation, factory or module. Null for everything else and for invalid registrations.
    /// </summary>
    public IMethodSymbol? Constructor
    {
        get;
        set;
    }

    /// <summary>
    /// The property name given in the attribute, not validated, or the one of the forwarded property. Null to derive it
    /// from the service type.
    /// </summary>
    public string? ExplicitName
    {
        get;
    } = explicitName;

    /// <summary>
    /// The field that holds an imported module, otherwise null.
    /// </summary>
    public string? FieldName
    {
        get;
        set;
    }

    public bool IsPublic
    {
        get;
        set;
    }

    /// <summary>
    /// The imported module that provides a <see cref="RegistrationKind.ModuleService"/>.
    /// </summary>
    public Registration? Module
    {
        get;
        set;
    }

    public RegistrationKind Kind
    {
        get;
    } = kind;

    public Location Location
    {
        get;
    } = location;

    /// <summary>
    /// Null if no property can be generated for the service.
    /// </summary>
    public string? PropertyName
    {
        get;
        set;
    }

    public ITypeSymbol ServiceType
    {
        get;
    } = serviceType;

    /// <summary>
    /// The implementation of a singleton, the type of a factory, or the service an alias refers to. Otherwise the same as
    /// <see cref="ServiceType"/>.
    /// </summary>
    public ITypeSymbol TargetType
    {
        get;
    } = targetType;

    /// <summary>
    /// The registrations that must be constructed before this one.
    /// </summary>
    public IEnumerable<Registration> GetDependencies()
    {
        return (AliasTarget ?? Module) is { } source
            ? [source]
            : Arguments.Select(argument => argument.Registration).OfType<Registration>();
    }
}

/// <summary>
/// A constructor argument: either a registered service or a constructor parameter of the container.
/// </summary>
internal readonly struct Argument(Registration? registration, IParameterSymbol? input)
{
    public IParameterSymbol? Input
    {
        get;
    } = input;

    public Registration? Registration
    {
        get;
    } = registration;
}
