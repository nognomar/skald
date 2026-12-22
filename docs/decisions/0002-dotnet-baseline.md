# ADR 0002: C# and .NET technology baseline

**Status:** Accepted  
**Recorded:** 2026-12-21

**Revised:** 2026-12-23

## Context

The project owner has substantial C#/.NET experience. A single primary language for engine and gameplay code simplifies iteration, tooling, debugging, and maintenance; a separate native-language core would add an additional boundary and development toolchain before a concrete need has been demonstrated.

## Decision

Use C# and .NET 11 for both SKALD's engine and gameplay code. Use native interoperability for capabilities that require it, such as graphics APIs. Evaluate Native AOT for components and deployment scenarios where it is appropriate; do not enable it globally or presume every component requires it.

Select Native AOT explicitly at publication time using the public MSBuild `PublishAot` property, rather than inferring publication mode from SDK implementation details. Preserve ordinary JIT builds for development and profiling. Future publication automation owns deployment-mode selection; no new build infrastructure is required for this decision.

Treat the standard .NET libraries as part of SKALD's technology baseline. Use their APIs directly; introduce engine-owned abstractions only for demonstrated engine-specific semantics or other concrete requirements, not merely for hypothetical portability.

Prefer native .NET SDK file-based C# applications for standalone repository automation, without requiring a separate script host.

## Consequences

- Target `net11.0` through shared MSBuild configuration and select the SDK via `global.json`.
- Evaluate interop libraries and dependencies against our .NET, deployment, correctness, and maintenance constraints.
- Manage native resource ownership and ABI requirements explicitly.
- Make any performance-driven departure from the baseline evidence-based, as described in [ADR 0004](0004-performance-policy.md).
