using System.ComponentModel;

namespace Skald.DependencyInjection;

/// <summary>
/// Supports generated containers and is not meant to be used directly. Marks the generated properties through which
/// other assemblies see the public services of a compiled container or module.
/// </summary>
[EditorBrowsable(EditorBrowsableState.Never)]
[AttributeUsage(AttributeTargets.Property)]
public sealed class GeneratedServiceAttribute : Attribute;
