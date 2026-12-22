namespace Skald.DependencyInjection;

/// <summary>
/// Creates a service registered with <see cref="FactoryAttribute{TService,TFactory}"/>.
/// </summary>
public interface IServiceFactory<T>
{
    /// <summary>
    /// Returns a new service. The container calls this once and takes ownership of the result, so an instance that
    /// already has an owner must not be returned; use <see cref="AliasAttribute{TService,TTarget}"/> to share one.
    /// </summary>
    T Create();
}
