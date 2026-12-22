# SKALD Roadmap

## Destination

Build the capabilities needed to produce our first game: a first-person atmospheric exploration experience set in a recently abandoned medieval-fantasy world. Work backward from a playable, explorable environment rather than implementing a general-purpose engine feature checklist.

The roadmap describes outcomes, not a fixed dependency graph or delivery schedule. Reorder work when a small vertical slice reveals a better sequence; adopt new subsystems only when the game needs them.

## Milestones

| Stage                  | Status             | Exit outcome                                                                                                                                                                           |
|------------------------|--------------------|----------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| 0. Foundation          | Complete           | Shared .NET configuration, a working solution, centralized build outputs, repository conventions, and a verified skill synchronization workflow. The initial repository commit exists. |
| 1. Platform            | Complete (Windows) | An application can open and close a window, process events, and measure elapsed frame time.                                                                                            |
| 2. Rendering bootstrap | Complete (Windows) | A Vulkan application presents a triangle, handles resize/minimize/restore, and shuts down cleanly.                                                                                     |
| 3. 3D rendering        | In progress        | A camera can view geometry with textures, basic materials, and lighting.                                                                                                               |
| 4. World               | Planned            | An environment can be represented, loaded, and updated with well-defined transforms and resource lifetimes.                                                                            |
| 5. Asset pipeline      | Planned            | The game can import and consume the required models, textures, and material data from its authoring workflow. Bring this work forward where it unlocks the first 3D scene.             |
| 6. Playable scene      | Planned            | A first-person player can explore a small authored location with movement, camera control, and basic collision.                                                                        |
| 7. Game foundation     | Planned            | The game can interact with objects, run its required gameplay logic, play audio, and persist necessary state.                                                                          |
| 8. Production pipeline | Planned            | Content creators can build, iterate on, validate, and ship the actual game content using the tooling the game requires.                                                                |

## First engineering milestone: First Triangle

Stages 1 and 2 form the first executable milestone. See [First Triangle](milestones/first-triangle.md) for scope, open decisions, and acceptance checks.

## Engineering milestone: First Cube

The first increment of Stage 3 is [First Cube](milestones/first-cube.md):
GPU geometry buffers, indexed rendering, transforms, perspective camera,
shader push constants, and depth-tested rendering of multiple colored cubes.
Implementation is in progress; see the milestone for verified steps. Coordinate and
mathematical conventions are in [ADR 0008](decisions/0008-spatial-coordinate-conventions.md).
After First Cube, continue Stage 3 with textures, basic materials, and lighting.

## Completed engineering milestone: Runtime Infrastructure

[Runtime Infrastructure](milestones/runtime-infrastructure.md) is complete on Windows: a bounded logging subsystem named Skald.Logging using standard .NET I/O, and source-generated application composition through Skald.DependencyInjection. The existing rendering baseline was exercised with both facilities, including Native AOT publication. The accepted direction is
in [ADR 0009](decisions/0009-runtime-file-system-and-logging.md)
and [ADR 0011](decisions/0011-compile-time-dependency-injection.md). Resume First Cube step 3.2; performance optimization remains deferred until a demonstrated need.

## First playable vertical slice

The next meaningful product milestone combines the smallest useful parts of stages 3–6: load a simple authored room from the chosen asset pipeline, display it with basic materials and lighting, and walk around it in first person. This is a practical way to discover the next engineering needs without inventing the entire world or gameplay architecture up front.

## Scope guardrails

- Do not build a universal graphics API, multi-platform layer, network stack, plugin system, general animation system, or full-scale editor ahead of a demonstrated need.
- Do not build an ECS, job system, custom allocator, or physics engine merely because game engines often have one. Evaluate those capabilities and external options when a concrete workload or game requirement justifies the decision.
- Do not assume a particular asset format, rendering architecture, physics library, windowing library, or binding approach until its trade-offs and actual requirements have been considered.
- Prefer a small complete milestone over parallel scaffolding that cannot yet be exercised. Keep platform, rendering, and resource ownership boundaries clear without inventing alternative implementations in advance.

The [decision log](decisions/README.md) records accepted engineering and architectural decisions. Open implementation questions belong in the relevant milestone until resolved.
