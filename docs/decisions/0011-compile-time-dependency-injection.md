# ADR 0011: Compile-time dependency injection

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

Runtime Infrastructure introduces file system and logging services and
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
- Start with a small vertical slice: singleton services, constructor
  injection, generated wiring, graph diagnostics, and deterministic
  disposal. Extend lifetimes, registration mechanisms, and configurable
  alternatives as current consumers require them.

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
  it to compose the file system and logging services.
- Concrete registration syntax, generator/runtime project split, scoped
  and transient semantics, configuration binding, and diagnostic identifiers
  remain implementation choices. Additional lifetime variants are not a
  requirement for the initial slice.
- Test compiler diagnostics with valid and invalid graphs, service identity,
  configuration selection when introduced, disposal order, and failure
  cleanup. Verify generated code and relevant AOT publish paths rather than
  assuming that source generation guarantees compatibility.
- This decision does not approve new packages, test frameworks, or build
  dependencies. Discuss any required compiler tooling references with the
  project owner before adding them.
- No general-purpose container feature parity, runtime assembly scanning,
  dynamic proxy generation, plugin discovery, or engine lifecycle framework
  is required by this decision.
