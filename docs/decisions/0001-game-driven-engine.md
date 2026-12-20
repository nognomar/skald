# ADR 0001: Game-driven in-house engine

**Status:** Accepted  
**Recorded:** 2026-12-21

## Context

SKALD exists to enable our own games. Building a general-purpose engine would impose extra functionality, compatibility, and tooling requirements that do not serve that purpose. At the same time, embedding every current game assumption directly in the engine would make subsequent games unnecessarily difficult to develop.

## Decision

Build capabilities driven by actual game requirements. Preserve straightforward modular boundaries and avoid both speculative abstractions and hard-coding game-specific assumptions into reusable systems. Plan backward from playable game outcomes, and implement small verifiable milestones.

## Consequences

- Treat the first game's requirements as the primary driver of engine scope.
- Introduce systems and abstraction boundaries when an identified requirement justifies them.
- Do not require commercial SDK compatibility, general multi-backend support, or feature parity with existing engines.
- Revisit the design when a concrete new game requirement exposes a limitation rather than trying to anticipate every eventuality.
