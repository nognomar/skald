namespace Skald.DependencyInjection;

/// <summary>
/// Registers the service returned by one call to <see cref="IServiceFactory{T}.Create"/>. The container constructs
/// and owns both the factory and the service; the factory itself does not become a service.
/// </summary>
/// <param name="name">The name of the generated property, or null to derive it from <typeparamref name="TService"/>.
/// It has no effect on dependency resolution.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class FactoryAttribute<TService, TFactory>(string? name = null) : Attribute
    where TService : class
    where TFactory : class, IServiceFactory<TService>
{
    /// <inheritdoc cref="SingletonAttribute{T}.Name"/>
    public string? Name
    {
        get;
    } = name;
}
