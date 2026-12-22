namespace Skald.DependencyInjection;

/// <summary>
/// Marks a partial class as a module: a separately constructed graph that owns its services and is meant to be
/// imported by containers. Importing is not supported yet.
/// </summary>
public interface IApplicationContainerModule : IDisposable;
