namespace Skald.DependencyInjection;

/// <summary>
/// Marks a partial class as a module: a separate graph that is generated in its own assembly, owns its services and
/// is imported into containers with <see cref="ImportAttribute{TModule}"/>. The generator implements it like a
/// container. Its constructor parameters are supplied by the importing container.
/// </summary>
public interface IApplicationContainerModule : IDisposable;
