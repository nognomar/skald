# ADR 0008: Spatial coordinate and mathematical conventions

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

First Cube introduces actual 3D vertex data, object transforms, a perspective
camera, and CPU-to-GPU matrix transfer. Inconsistent coordinate or matrix
conventions would affect rendering, gameplay, input, physics, and future asset
import. Establish shared conventions before implementing these systems.

## Decision

| Convention                              | Value                          |
|-----------------------------------------|--------------------------------|
| World coordinate system                 | Right-handed                   |
| Up                                      | +Y                             |
| Default camera forward                  | -Z                             |
| Camera right in its default orientation | +X                             |
| Unit of distance                        | Meter (1 world unit = 1 meter) |
| Angles in mathematical APIs             | Radians                        |

- Use `System.Numerics` types, including `Vector3`, `Quaternion`, and
  `Matrix4x4`, for the initial math implementation rather than building a new
  math library.
- Use the row-vector transformation convention of System.Numerics. Apply model,
  view, and projection in that order: on CPU, a position transforms as
  `p * Model * View * Projection`, with `MVP = Model * View * Projection`.
  Model transforms local coordinates into world space, view transforms world
  coordinates into camera space, and projection transforms camera coordinates
  into clip space.
- Use quaternions for object orientation. The initial Transform represents
  position, rotation, and scale; introduce hierarchy only when required.
- Use perspective projection with a positive near distance and a farther far
  distance. Derive aspect ratio from the actual drawable extent, not logical
  window dimensions.
- Preserve the mathematical world convention at the rendering boundary. For
  Vulkan, use the zero-to-one normalized depth range. Handle the vertical
  framebuffer convention exactly once, rather than changing world axes.
- Explicitly verify the matrix layout and multiplication convention at the
  C#/shader boundary. In the default column-vector GLSL formulation
  `gl_Position = mvp * vec4(position, 1.0)`, the GPU matrix must be the
  mathematical transpose of the CPU row-vector MVP. For a column-major
  mat4, sequential CPU row data can already represent that transpose when
  read as columns; do not add an accidental second transpose. Validate the
  actual uploaded layout and shader result instead of relying on assumptions.

## Rationale

A common right-handed, Y-up world and meter-based distances give gameplay and
rendering a stable shared language. System.Numerics already provides the
required operations. Its row-vector convention is compatible with GLSL
column-vector mathematics when the memory layout and mathematical transpose
are accounted for explicitly.

Keeping backend-specific coordinate adjustments at the boundary avoids
spreading Vulkan conventions into gameplay transforms or authored geometry.

## Consequences

- Include tests for identity, translation, rotation, scale, matrix composition,
  camera view/projection, and CPU/shader agreement.
- Verify winding and culling after applying the framebuffer Y convention.
  The exact Y correction mechanism (projection or viewport) remains an
  implementation choice; choose one, document it, and test it.
- Do not assume future mesh authoring conventions, physics or asset import
  requirements beyond these agreed world conventions.
- This ADR does not establish a new math library, scene hierarchy, camera
  controller, or rendering abstraction. The first consumer is the
  [First Cube milestone](../milestones/first-cube.md).
