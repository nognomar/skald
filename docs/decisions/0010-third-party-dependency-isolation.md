# ADR 0010: Isolation of third-party dependencies

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

The current Vulkan technical sandbox uses Vortice.Vulkan directly and
consumes Vulkan types exposed by Skald.Rendering.Vulkan. This is useful for
verifying a native graphics integration, but it would couple production
consumers to the selected binding library and graphics API.

A replaceable implementation is not an effective boundary if consumers must
also change their contracts, types, and behavior when the dependency changes.

## Decision

- Isolate third-party libraries, SDKs, and native API details in the
  projects responsible for integrating them. Production consumers depend on
  SKALD-owned contracts, not external dependency contracts.
- Do not expose third-party types, handles, enums, callbacks, exceptions,
  generic constraints, or resource ownership conventions through production
  subsystem boundaries. Translate them within the integration project.
  Standard C# and .NET types are not third-party dependencies.
- Production consumer projects must not directly use a dependency that is
  owned by another subsystem, including through transitive package
  references. Separate dependency-specific implementation from the engine
  contract; introduce a dedicated contracts project only when the actual
  dependency graph requires it.
- Define contracts in terms of the engine's current requirements, not as
  one-to-one copies of external APIs. Do not invent a universal interface,
  alternate implementation, or speculative abstraction merely to satisfy
  this rule.
- Technical experiments and integration checks in Skald.Sandbox may use
  dependency-specific types directly. This exception is not a production
  API precedent; sandbox-specific code must not become a dependency of
  production code.

## Rationale

Localizing third-party contracts reduces the number of projects affected by
library upgrades or replacements and keeps external ownership and lifetime
rules within the responsible subsystem. It also permits a concrete
implementation without requiring an artificial interface for every class.

An engine-owned contract limits coupling; it does not guarantee that a
different graphics API or platform can be substituted without any design
changes.

## Consequences

- The existing Vulkan Sandbox may continue using Vortice-specific contracts
  for First Cube. Introduce a narrow SKALD-owned rendering boundary before
  exposing rendering functionality to production consumers.
- As new runtime subsystems are introduced, establish their production
  boundaries from the start. Check both project dependencies and public
  contract types in reviews; hiding a package reference alone does not
  prevent contract leakage.
- This decision refines the concrete integration approach in
  [ADR 0006](0006-platform-and-vulkan.md) and the sandbox/backend ownership
  boundary in [ADR 0007](0007-rendering-and-shader-ownership.md). It does
  not require replacing the verified sandbox or creating a generalized
  rendering abstraction now.
- Exact engine-owned contract shapes and any automated architecture
  verification mechanism remain implementation choices. Do not add an
  analyzer or other dependency without owner approval.
