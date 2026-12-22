namespace Skald.DependencyInjection;

/// <summary>
/// Marks a partial class as an application container. The generator implements its partial constructor, one typed
/// property per registered service, and disposal of the services the container owns.
/// </summary>
/// <remarks>
/// The owner of a container disposes it once, from one thread at a time. Repeated disposal has no effect.
/// </remarks>
public interface IApplicationContainer : IDisposable;
