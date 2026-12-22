namespace Skald.DependencyInjection;

/// <summary>
/// Imports a module into a container. The container constructs and owns one instance of the module, supplies its
/// constructor parameters like those of a service, and exposes its public services under their property names. The
/// module itself does not become a service, and its internal services stay hidden.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ImportAttribute<TModule> : Attribute
    where TModule : class, IApplicationContainerModule;
