# ADR 0011: Compile-time dependency injection

**Status:** Accepted

**Recorded:** 2026-12-21

**Revised:** 2026-12-22

## Context

Runtime Infrastructure introduces a logging subsystem and
requires explicit composition of their configuration, ownership, and
lifetime. Future engine and gameplay systems will also need configurable
implementations without depending on their integration technologies.
Handwritten composition alone would become increasingly repetitive as the
application graph grows.

## Decision

- Implement an in-house compile-time dependency injection container named
  `Skald.DependencyInjection`, using C# source generators to produce strongly
  typed composition code. Do not introduce a general-purpose DI framework
  as a runtime dependency.
- Prefer explicit constructor injection. The application composition root
  owns registration and implementation selection; individual subsystems
  must not select the concrete technologies of neighboring subsystems.
- Generate construction and dependency wiring at compile time rather than
  discovering constructors, compiling expressions, or generating code at
  runtime. Preserve Native AOT compatibility.
- Diagnose invalid statically known dependency graphs during compilation,
  including missing and ambiguous registrations, cycles, and invalid
  constructor selection. Validate lifetime compatibility when multiple
  lifetimes are supported.
- Allow application configuration to select among statically registered
  implementation alternatives at startup. Validate known alternatives at
  compile time and actual configuration values at runtime. Do not require
  compiling the game again simply to select an already supported backend.
- Keep resource ownership and disposal explicit. Separate DI composition
  from engine lifecycle orchestration, frame scheduling, and gameplay
  execution. Resolve dependencies at composition or scope creation, not on
  hot frame or entity processing paths. Do not use a global service locator.
- Start with singleton services, constructor injection, factories, aliases,
  generated wiring, graph diagnostics, deterministic disposal, modules and
  parent containers. Extend lifetimes and configurable alternatives as actual
  consumers require them.

### Declaration and registration

- Use partial classes implementing `IApplicationContainer` or
  `IApplicationContainerModule` to identify containers and modules. Both
  contracts extend `IDisposable`; there is no runtime resolution interface.
  Use their marker roles for generic constraints instead of redundant
  container/module attributes.
- Declare external dependencies in a partial instance constructor. Its
  generated implementation constructs the graph. A parameter whose concrete
  type implements `IApplicationContainer` identifies the parent container;
  other parameters provide externally owned dependencies. No input
  registration attribute or static construction method is required.
- `[Singleton<T>]` owns an instance of a concrete service;
  `[Singleton<TService, TImplementation>]` owns an instance provided through
  the specified service contract. Each registration creates a distinct
  instance, including registrations with the same implementation type.
- `[Factory<TService, TFactory>]` owns a service constructed by a factory
  implementing `IServiceFactory<TService>` with a `Create()` method. The
  factory receives its dependencies through constructor injection. Its
  produced service is owned by the container, not by the factory. Factories
  must return a new owned service rather than an existing borrowed service.
- `[Alias<TService, TTarget>]` exposes an existing, compatible registration
  through another service contract. It creates no object and owns nothing.
  A missing target is a compilation error; neither an alias nor an unresolved
  constructor parameter implicitly creates a registration.
- Generate strongly typed service properties. Visibility follows the effective
  accessibility of the registered service contract, not of its implementation.
  Public contracts are public; internal contracts remain internal. There is
  no separate export attribute or generic runtime service lookup.
- All singleton, factory and alias registration attributes accept an optional
  `string? name = null` constructor argument for the generated property name.
  Preserve automatic naming when omitted (including stripping the conventional
  interface `I` prefix). Validate explicit identifiers and diagnose collisions;
  never silently rename a service. A property name is not a service key and
  does not change type-based resolution, uniqueness, identity, lifetime, or
  visibility. Importers and child containers preserve the original property
  names of the services they forward.

### Modules and parent containers

- `[Import<TModule>]` imports a module implementing
  `IApplicationContainerModule`. Generate its construction and internal wiring
  in the assembly declaring it, retaining access to internal implementations.
  Importers provide the module's constructor dependencies and see only its
  public registered services through typed proxy properties. Do not promote
  internal registrations into the importing container, including when both
  types are in the same assembly. An imported module has one instance per
  owning container. Treat a module as an atomic construction and ownership
  boundary; do not flatten its internal graph across assemblies.
- The generator marks generated public service properties with
  `GeneratedServiceAttribute` as a shared compile-time metadata protocol.
  This allows downstream generators to recognize registered and forwarded
  services in compiled assemblies, including reference assemblies, without
  mistaking unrelated public properties for services. The attribute is not
  a user-facing registration or export mechanism and is not used for runtime
  resolution. Validate the public instance property shape when reading it;
  the marker alone does not override accessibility or establish ownership.
- Distinguish module composition from parent container composition. A child
  borrows the public registered services of an already constructed, concrete
  parent instance; it does not construct them again or inherit the parent
  class. One immediate parent suffices to form a hierarchy. Parent containers
  cannot resolve from their children. In the initial design, overlapping
  visible registrations are compilation errors, not implicit overrides.
- Engine, Editor and Game can use separate containers, with Editor and Game
  borrowing services from Engine. Recreating a game container must not
  recreate or dispose engine services. Engine lifecycle and world reset
  remain distinct from DI.

### Ownership and lifetime

- Construct singleton registrations eagerly, once per owning container or
  module, in dependency order. A factory and its product, where disposable,
  are owned by the scope constructing them; the product is disposed first.
  Dispose owned instances and imported modules in reverse construction order.
  Aliases, parent services and supplied constructor arguments are borrowed;
  do not dispose or recreate them. The application owner disposes children
  before parents.
- Clean up successfully constructed owned instances on partial construction
  failure. A failed disposal must not prevent cleanup of other owned objects;
  preserve construction and cleanup failures. Disposal is idempotent. The
  first slice supports synchronous disposal, not asynchronous lifetimes.

## Rationale

Application-owned composition supports dependency isolation established by
[ADR 0010](0010-third-party-dependency-isolation.md). A generated graph can
move structural validation to compilation and avoid runtime reflection in
service construction. Runtime options can still select a known graph
without introducing dynamic type discovery.

Explicit ownership and a separate lifecycle are especially important for
native engine resources whose shutdown order matters.

## Consequences

- Introduce the initial DI implementation during
  [Runtime Infrastructure](../milestones/runtime-infrastructure.md) and use
  it to compose logging and its configuration.
- Scoped and transient semantics, configuration binding, diagnostic
  identifiers and remaining generator implementation details are open. Keep
  declarations/runtime support in `Skald.DependencyInjection` and compiler
  tooling in `Skald.DependencyInjection.Generator`. Additional lifetime
  variants are not a requirement for the initial slice.
- Test compiler diagnostics with valid and invalid graphs, service identity,
  factory and alias semantics, cross-assembly module visibility, parent-child
  ownership, configuration selection when introduced, disposal order, and
  failure cleanup. Verify generated code and relevant AOT publish paths
  rather than assuming that source generation guarantees compatibility.
- The owner approves `Microsoft.CodeAnalysis.CSharp` exclusively for the
  generator and its tests. Select a released version compatible with the
  repository SDK, pin it centrally, and keep Roslyn out of the runtime
  dependency closure. This approval does not extend to additional direct
  packages, test frameworks, or build dependencies.
- No general-purpose container feature parity, runtime assembly scanning,
  dynamic proxy generation, plugin discovery, or engine lifecycle framework
  is required by this decision.
