# Decision log

This directory contains concise Architecture Decision Records (ADRs) for SKALD. A decision becomes accepted only after the project owner agrees to it. A roadmap item or proposed implementation is not evidence of an accepted decision.

## Accepted decisions

| ID   | Decision                                                                                       | Status   |
|------|------------------------------------------------------------------------------------------------|----------|
| 0001 | [Game-driven in-house engine](0001-game-driven-engine.md)                                      | Accepted |
| 0002 | [C# and .NET technology baseline](0002-dotnet-baseline.md)                                     | Accepted |
| 0003 | [Repository and build layout](0003-repository-and-build-layout.md)                             | Accepted |
| 0004 | [Evidence-driven performance and unsafe code](0004-performance-policy.md)                      | Accepted |
| 0005 | [Harness-agnostic agent infrastructure](0005-agent-infrastructure.md)                          | Accepted |
| 0006 | [SDL3 platform and Vulkan rendering](0006-platform-and-vulkan.md)                              | Accepted |
| 0007 | [Rendering and shader ownership](0007-rendering-and-shader-ownership.md)                       | Accepted |
| 0008 | [Spatial coordinate and mathematical conventions](0008-spatial-coordinate-conventions.md)      | Accepted |
| 0009 | [Runtime file system and logging](0009-runtime-file-system-and-logging.md)                     | Accepted |
| 0010 | [Isolation of third-party dependencies](0010-third-party-dependency-isolation.md)              | Accepted |
| 0011 | [Compile-time dependency injection](0011-compile-time-dependency-injection.md)                 | Accepted |
| 0012 | [Repository-local development dependencies](0012-repository-local-development-dependencies.md) | Accepted |
| 0013 | [Testing framework](0013-testing-framework.md)                                                 | Accepted |

## Convention

- Name records `NNNN-short-title.md`, with monotonically increasing IDs.
- Record the context, decision, rationale, consequences, and status. The recorded date identifies the original record; use a revision date where useful.
- Keep ADRs as living documentation of current decisions. Revise an existing ADR in place when the project owner approves a change to that decision; add a new ADR for a distinct decision, not as a mandatory replacement. Remove obsolete records that no longer describe a current decision. Git preserves the history.
- Record decisions that materially affect architecture, tooling, or engineering policy. Keep ordinary implementation notes near the code and task-specific acceptance criteria in the relevant milestone.
- Update the index and affected references when adding, revising, or removing a record.

The [First Triangle milestone](../milestones/first-triangle.md) tracks implementation and verification of ADRs 0006 and 0007. The [First Cube milestone](../milestones/first-cube.md) introduces the first 3D geometry and verifies the conventions of ADR 0008.

The [Runtime Infrastructure milestone](../milestones/runtime-infrastructure.md) implements ADRs 0009 and 0011 before First Cube step 3.2.
