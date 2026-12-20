# ADR 0007: Rendering and shader ownership

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

First Triangle verified the end-to-end Vulkan path, but its prototype combined
frame infrastructure, specific shaders, pipeline state, and demo drawing inside
the Vulkan backend. This would make each new rendering scenario an engine
implementation change and make the backend build depend on a shader compiler.

## Decision

- Keep window surface, device, swapchain, frame synchronization, command recording,
  and presentation infrastructure in Skald.Rendering.Vulkan.
- Keep demonstration-specific pipeline selection, SPIR-V resources, clear color,
  and draw commands in Skald.Sandbox. The backend consumes SPIR-V bytes and never
  loads a particular application's shader resources.
- Provide a concrete Vulkan pipeline resource and a scoped frame recording API.
  For the current use case, the renderer manages a single on-screen color pass
  and invokes a synchronous callback for draw commands. The consumer owns its
  graphics pipelines and disposes them before the renderer.
- Compile shader source offline in the project that owns it. Opt in to the
  shared build/Skald.Shaders.targets using Shader items; embed generated SPIR-V
  in that consuming assembly. Generated artifacts remain under .build.
- Do not add Render Graph, a universal graphics backend, a complete asset
  pipeline, or support for additional rendering passes until required.

## Consequences

- The Vulkan backend can be built without the Vulkan SDK shader toolchain.
  The sandbox build still requires glslc; the runtime requires only the driver
  and compiled shader assets.
- The concrete API presently supports one color attachment, vertex-index
  geometry, and a single in-flight frame. Additional GPU resource types and
  rendering capabilities will be introduced as the 3D milestone requires them.
- Revalidate First Triangle output and resource lifecycle after the refactor.
  This decision refines, rather than replaces, the technology choices of
  [ADR 0006](0006-platform-and-vulkan.md).
