namespace Skald.DependencyInjection;

/// <summary>
/// Registers one instance of <typeparamref name="T"/>, constructed and owned by the container.
/// </summary>
/// <param name="name">The name of the generated property, or null to derive it from <typeparamref name="T"/>. It has
/// no effect on dependency resolution.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SingletonAttribute<T>(string? name = null) : Attribute
    where T : class
{
    /// <summary>
    /// The explicit name of the generated property, or null.
    /// </summary>
    public string? Name
    {
        get;
    } = name;
}

/// <summary>
/// Registers one instance of <typeparamref name="TImplementation"/>, constructed and owned by the container, as
/// <typeparamref name="TService"/>. The implementation type itself does not become a service, and every registration
/// has its own instance.
/// </summary>
/// <param name="name">The name of the generated property, or null to derive it from <typeparamref name="TService"/>.
/// It has no effect on dependency resolution.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class SingletonAttribute<TService, TImplementation>(string? name = null) : Attribute
    where TService : class
    where TImplementation : class, TService
{
    /// <inheritdoc cref="SingletonAttribute{T}.Name"/>
    public string? Name
    {
        get;
    } = name;
}
