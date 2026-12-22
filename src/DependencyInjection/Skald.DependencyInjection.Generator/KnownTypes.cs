using Microsoft.CodeAnalysis;

namespace Skald.DependencyInjection.Generator;

/// <summary>
/// The types of the runtime library and .NET that the analysis has to recognize.
/// </summary>
internal sealed class KnownTypes
{
    private const string Namespace = "Skald.DependencyInjection.";

    private KnownTypes(Compilation compilation, INamedTypeSymbol container, INamedTypeSymbol module)
    {
        Container = container;
        Module = module;
        Singleton = compilation.GetTypeByMetadataName(Namespace + "SingletonAttribute`1");
        SingletonWithContract = compilation.GetTypeByMetadataName(Namespace + "SingletonAttribute`2");
        Factory = compilation.GetTypeByMetadataName(Namespace + "FactoryAttribute`2");
        Alias = compilation.GetTypeByMetadataName(Namespace + "AliasAttribute`2");
        Import = compilation.GetTypeByMetadataName(Namespace + "ImportAttribute`1");
        ServiceFactory = compilation.GetTypeByMetadataName(Namespace + "IServiceFactory`1");
        Disposable = compilation.GetSpecialType(SpecialType.System_IDisposable);
        AsyncDisposable = compilation.GetTypeByMetadataName("System.IAsyncDisposable");
        GeneratedService = compilation.GetTypeByMetadataName(Namespace + "GeneratedServiceAttribute");
        Object = compilation.GetSpecialType(SpecialType.System_Object);
    }

    public INamedTypeSymbol? Alias
    {
        get;
    }

    public INamedTypeSymbol? AsyncDisposable
    {
        get;
    }

    public INamedTypeSymbol Container
    {
        get;
    }

    public INamedTypeSymbol Disposable
    {
        get;
    }

    public INamedTypeSymbol? Factory
    {
        get;
    }

    public INamedTypeSymbol? GeneratedService
    {
        get;
    }

    public INamedTypeSymbol? Import
    {
        get;
    }

    public INamedTypeSymbol Module
    {
        get;
    }

    public INamedTypeSymbol Object
    {
        get;
    }

    public INamedTypeSymbol? ServiceFactory
    {
        get;
    }

    public INamedTypeSymbol? Singleton
    {
        get;
    }

    public INamedTypeSymbol? SingletonWithContract
    {
        get;
    }

    /// <summary>
    /// Returns null if the compilation does not reference the runtime library.
    /// </summary>
    public static KnownTypes? TryCreate(Compilation compilation)
    {
        var container = compilation.GetTypeByMetadataName(Namespace + "IApplicationContainer");
        var module = compilation.GetTypeByMetadataName(Namespace + "IApplicationContainerModule");
        return container is null || module is null ? null : new KnownTypes(compilation, container, module);
    }

    /// <summary>
    /// Whether the type is the interface itself or implements it.
    /// </summary>
    public static bool Implements(ITypeSymbol type, INamedTypeSymbol? contract)
    {
        return contract is not null
               && (SymbolEqualityComparer.Default.Equals(type, contract) || type.AllInterfaces.Contains(contract, SymbolEqualityComparer.Default));
    }

    public bool IsContainerOrModule(ITypeSymbol type)
    {
        return Implements(type, Container) || Implements(type, Module);
    }

    public bool IsGeneratedService(ISymbol member)
    {
        return GeneratedService is not null && member.GetAttributes().Any(attribute => SymbolEqualityComparer.Default.Equals(attribute.AttributeClass, GeneratedService));
    }

    public bool IsOnlyAsyncDisposable(ITypeSymbol type)
    {
        return Implements(type, AsyncDisposable) && !Implements(type, Disposable);
    }
}
