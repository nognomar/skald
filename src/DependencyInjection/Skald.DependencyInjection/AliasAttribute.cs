namespace Skald.DependencyInjection;

/// <summary>
/// Exposes the existing registration of <typeparamref name="TTarget"/> as <typeparamref name="TService"/> too. An
/// alias constructs nothing and owns nothing; without a registered target the compilation fails.
/// </summary>
/// <param name="name">The name of the generated property, or null to derive it from <typeparamref name="TService"/>.
/// It has no effect on dependency resolution.</param>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class AliasAttribute<TService, TTarget>(string? name = null) : Attribute
    where TService : class
    where TTarget : class, TService
{
    /// <inheritdoc cref="SingletonAttribute{T}.Name"/>
    public string? Name
    {
        get;
    } = name;
}
