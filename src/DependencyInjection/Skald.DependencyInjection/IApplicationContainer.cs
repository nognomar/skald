namespace Skald.DependencyInjection;

/// <summary>
/// Marks a partial class as an application container. The generator implements its partial constructor, one typed
/// property per registered service, and disposal of the services the container owns.
/// </summary>
/// <remarks>
/// <para>
/// A constructor parameter whose type is another container makes that container the parent. The public services of
/// the parent are available in the child, but remain owned by the parent, which must be disposed later.
/// </para>
/// <para>
/// The owner of a container disposes it once, from one thread at a time. Repeated disposal has no effect.
/// </para>
/// </remarks>
public interface IApplicationContainer : IDisposable;
