# Skald.DependencyInjection

Compile-time composition of applications. The architectural direction is in
[ADR 0011](../../../docs/decisions/0011-compile-time-dependency-injection.md).
This project contains the declarations and a small amount of runtime support;
`Skald.DependencyInjection.Generator` implements the declared containers during
compilation.

Local graphs are implemented. Importing modules (`[Import<TModule>]`) and
parent containers are not supported yet and are reported as errors.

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

## Contract

- **Registrations.** `Singleton<T>` and `Singleton<TService, TImplementation>`
  construct a class. `Factory<TService, TFactory>` constructs a factory and
  calls its `Create()` once. `Alias<TService, TTarget>` exposes an existing
  registration, possibly another alias, through another type and constructs
  nothing. Every singleton and factory registration has its own instance, even
  if several name the same implementation.
- **Resolution.** A constructor parameter receives the service or container
  constructor input of exactly its type. Implementation types, factories and
  unregistered classes are not services. Parameters with default values are
  resolved like all others. A type can have one registration or input.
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
  has an owner; this is not detected.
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

## Diagnostics

All diagnostics are errors and cannot be suppressed.

| ID      | Meaning                                                                        |
|---------|--------------------------------------------------------------------------------|
| SKDI001 | The class cannot be a container                                                |
| SKDI002 | The partial constructor of the container is missing or unsupported             |
| SKDI003 | Registrations on a class that is neither a container nor a module              |
| SKDI004 | Module import or parent container, which are not supported yet                 |
| SKDI005 | Several registrations or inputs of one type                                    |
| SKDI006 | Constructor parameter without a registration or input                          |
| SKDI007 | Alias target is not registered                                                 |
| SKDI008 | Dependency cycle, including through factories and aliases                      |
| SKDI009 | Implementation or factory without an accessible constructor                    |
| SKDI010 | Implementation or factory with several accessible constructors                 |
| SKDI011 | Unsupported constructor: parameter modifiers, unset required members, obsolete |
| SKDI012 | Type that cannot be registered                                                 |
| SKDI013 | Service property name collision; choose an explicit name                       |
| SKDI014 | Type that can only be disposed asynchronously                                  |
| SKDI015 | Service or input whose nullable annotations do not fit the parameter           |
| SKDI016 | `dynamic` constructor parameter of an implementation or factory                |
| SKDI017 | Explicit property name that is not an identifier                               |

Incompatible types violate the generic constraints of the attributes and are
reported by the compiler. This includes nullable annotations (CS8631, a warning
and therefore an error in this repository).
