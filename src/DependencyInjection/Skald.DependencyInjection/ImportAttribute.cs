namespace Skald.DependencyInjection;

/// <summary>
/// Imports a module. Not supported yet: the generator reports an error for every use.
/// </summary>
[AttributeUsage(AttributeTargets.Class, AllowMultiple = true, Inherited = false)]
public sealed class ImportAttribute<TModule> : Attribute
    where TModule : class, IApplicationContainerModule;
