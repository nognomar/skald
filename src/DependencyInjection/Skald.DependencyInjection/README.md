# Skald.DependencyInjection

Compile-time composition of applications. The architectural direction is in
[ADR 0011](../../../docs/decisions/0011-compile-time-dependency-injection.md).
This project contains the declarations and a small amount of runtime support;
`Skald.DependencyInjection.Generator` implements the declared containers during
compilation.

## Usage

Reference the library and, as an analyzer, the generator. The generator and
Roslyn do not become part of the application:

```xml
<ProjectReference Include=".../Skald.DependencyInjection.csproj"/>
<ProjectReference Include=".../Skald.DependencyInjection.Generator.csproj" OutputItemType="Analyzer" ReferenceOutputAssembly="false"/>
```

Declare a container with its registrations and a partial constructor for
everything it receives from outside:

```csharp
[Singleton<LoggingRuntime>]
[Factory<Logger, ApplicationLoggerFactory>]
public sealed partial class ApplicationContainer : IApplicationContainer
{
    public partial ApplicationContainer(LoggingOptions options);
}

using var container = new ApplicationContainer(options);
container.Logger.Info("Started");
```

[`SandboxContainer`](../../Tools/Skald.Sandbox/SandboxContainer.cs) is a complete
example that is also published with Native AOT.

### Modules

A module is a separate graph that is generated in its own assembly. Public
services of a module can have internal implementations:

```csharp
[Singleton<SteamClient>]
[Alias<IAchievements, SteamClient>]
public sealed partial class SteamModule : IApplicationContainerModule
{
    public partial SteamModule(Logger logger);
}

[Import<SteamModule>]
[Factory<Logger, ApplicationLoggerFactory>]
public sealed partial class EngineContainer : IApplicationContainer
{
    public partial EngineContainer();
}
```

If `SteamClient` is internal and `IAchievements` is public, `EngineContainer`
has the property `Achievements` but nothing that reveals the client. Assemblies
that declare modules or containers need both references shown above.

### Parent containers

A container can use the public services of another one, which it receives
through its constructor:

```csharp
[Singleton<Level>]
public sealed partial class LevelContainer : IApplicationContainer
{
    public partial LevelContainer(EngineContainer engine);
}
```

## Contract

- **Registrations.** `Singleton<T>` and `Singleton<TService, TImplementation>`
  construct a class. `Factory<TService, TFactory>` constructs a factory and
  calls its `Create()` once. `Alias<TService, TTarget>` exposes an existing
  registration, possibly another alias, through another type and constructs
  nothing. Every singleton and factory registration has its own instance, even
  if several name the same implementation.
- **Resolution.** A constructor parameter receives the service or container
  constructor input of exactly its type. Implementation types, factories and
  unregistered classes are not services, nor are containers and modules.
  Parameters with default values are resolved like all others. Each type comes
  from only one registration, imported module, parent or input; nothing is
  overridden.
- **Imports.** The container constructs one instance of each imported module,
  even if it is imported repeatedly, and resolves the constructor parameters of
  the module like those of a service. The public services of the module become
  services of the container under the same property names. Internal services,
  other public members and the module itself do not, even within one assembly.
  A module cannot import modules or have a parent; the container connects
  modules by passing services of one to the constructor of another. A module is
  constructed as a whole, so modules that need each other are a cycle.
- **Parents.** A constructor parameter whose type is a concrete, non-generic
  container class is the parent; there can be only one. Its public services,
  including imported and inherited ones, become services of the child under the
  same property names. Its constructor inputs and internal services do not.
- **Constructors.** Implementations and factories need exactly one constructor
  accessible to the container.
- **Construction.** The container constructor creates all services in
  dependency order, otherwise in declaration order.
- **Properties.** Each service has a property named after its type without type
  arguments, and without the `I` prefix of interfaces. It is public if the type
  is effectively public, otherwise internal. An alias property returns the
  property of its target.
- **Property names.** Every registration attribute accepts an optional name for
  its property. A name does not affect resolution, uniqueness, visibility,
  identity or ownership. It must be a C# identifier without `@`; keywords are
  escaped. `Renderer` and `IRenderer` have the same automatic name, so exposing
  both needs one explicit name:

  ```csharp
  [Singleton<Renderer>("RendererInstance")]
  [Alias<IRenderer, Renderer>]
  ```

  This generates `RendererInstance` of type `Renderer`, and `Renderer` of type
  `IRenderer`, both returning the same object.
- **Nullability.** A dependency must be compatible with the nullable annotations
  of the parameter, including those of type arguments and their variance. This
  applies to services and constructor inputs.
- **`dynamic`.** Parameters of implementations and factories must not be
  `dynamic`, because their constructor would be bound at runtime. `object` and
  type arguments such as `List<dynamic>` are supported.
- **Ownership.** The container owns the instances of singletons, factories and
  factory products, and disposes them in reverse construction order. The actual
  object decides whether it is disposable, not its registered type. Constructor
  inputs are never disposed. A factory must not return an instance that already
  has an owner; this is not detected. The container also owns its modules, which
  own their services. The services of a parent stay owned by the parent, which
  must outlive its children; this is not checked.
- **Disposal.** Repeated disposal has no effect. After a failure the remaining
  services are still disposed, and an `AggregateException` reports all
  failures. Concurrent disposal is not supported. Service properties keep
  returning disposed services.
- **Failed construction.** Everything constructed so far is disposed and the
  original exception is rethrown. If disposal fails too, an
  `AggregateException` contains the original exception first.
- **Asynchronous disposal** is not supported. Types known to implement only
  `IAsyncDisposable` are compilation errors; a factory product found to do so
  at runtime makes construction fail, and is itself not released.

A container is a top-level, non-generic partial class without a base class. It
can have other members, but no other constructor and no `Dispose` method.

Generated public service properties carry `GeneratedServiceAttribute`, by which
the generator recognizes them in other assemblies. It must not be applied
manually. Containers and modules of other assemblies therefore have to be
compiled with this generator. The attribute does not override visibility: on
anything but a public instance property with a public getter and a public type,
it is ignored.

## Diagnostics

All diagnostics are errors and cannot be suppressed.

| ID      | Meaning                                                                      |
|---------|------------------------------------------------------------------------------|
| SKDI001 | The class cannot be a container                                              |
| SKDI002 | The partial constructor of the container is missing or unsupported           |
| SKDI003 | Registrations on a class that is neither a container nor a module            |
| SKDI004 | Unsupported import or parent container                                       |
| SKDI005 | Type provided by more than one registration, module, parent or input         |
| SKDI006 | Constructor parameter whose type nothing provides                            |
| SKDI007 | Alias target is not registered                                               |
| SKDI008 | Dependency cycle, including through factories, aliases, modules and parents  |
| SKDI009 | Implementation or factory without an accessible constructor                  |
| SKDI010 | Implementation or factory with several accessible constructors               |
| SKDI011 | Unsupported constructor, for example with parameter modifiers or a container |
| SKDI012 | Type that cannot be registered                                               |
| SKDI013 | Service property name collision; choose an explicit name                     |
| SKDI014 | Type that can only be disposed asynchronously                                |
| SKDI015 | Service or input whose nullable annotations do not fit the parameter         |
| SKDI016 | `dynamic` constructor parameter of an implementation or factory              |
| SKDI017 | Explicit property name that is not an identifier                             |

An error in a module or parent of the same assembly is reported only there, not
again for each container that uses it.

Incompatible types violate the generic constraints of the attributes and are
reported by the compiler. This includes nullable annotations (CS8631, a warning
and therefore an error in this repository).
