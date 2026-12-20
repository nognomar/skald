# ADR 0006: SDL3 platform and Vulkan rendering

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

First Triangle requires a desktop window, event processing, native Vulkan loading, surface creation, and GPU presentation. Windows is the initial verification environment, but the platform technology should not unnecessarily prevent a future Linux port.

## Decision

- Use SDL3 through the MIT-licensed [ppy.SDL3-CS](https://github.com/ppy/SDL3-CS) bindings for desktop windowing, platform events, and Vulkan surface integration. SDL3 itself uses the zlib license.
- Use [Vortice.Vulkan](https://github.com/amerkoleci/Vortice.Vulkan) (MIT) for direct Vulkan interaction. SDL does not own the renderer, swapchain, or graphics device.
- Require Vulkan 1.3, dynamic rendering, synchronization2, and presentation support through the swapchain extension. Query and enable required capabilities explicitly.
- Use GLSL for First Triangle and compile to SPIR-V offline with the LunarG Vulkan SDK's glslc tool. This does not establish GLSL as the permanent or exclusive shader language.
- Use Vulkan validation in development when available. The installed graphics driver supplies the runtime loader; the development SDK is not an end-user requirement.
- Begin with concrete projects: `Skald.Platform.Sdl`, `Skald.Rendering.Vulkan`, and the executable `Skald.Sandbox`. Organize implementation project names by technology, not by the initial verification OS.
- Keep the native window, instance, surface, device, and swapchain lifetimes explicit. Keep the initial event and rendering loop on the main thread; introduce additional threads or generic backends only for demonstrated needs.
- The project owner installs external SDKs and development tools. NuGet dependency versions are maintained centrally in the repository.

## Rationale

SDL3 covers platform needs beyond window creation, including input, without imposing a graphics architecture. GLFW is a viable smaller alternative, while direct Win32 interop would require platform-specific maintenance. Vortice provides focused low-level bindings rather than our own ABI generator or a higher-level rendering framework. Its upstream examples also use SDL3-CS. Vulkan 1.3 provides modern rendering and
synchronization facilities without requiring the latest API version.

## Consequences

- Windows is the first target for verification; Linux support is not yet an accepted deliverable.
- Confirm native asset deployment, loader ownership and dispatch, failure cleanup, and actual graphics capability at runtime. Native AOT remains an explicit compatibility experiment rather than a milestone requirement.
- Keep SDL and Vulkan details out of gameplay code. No speculative platform contracts or alternate graphics backends are required.
- Initial package versions are tracked in `Directory.Packages.props`; the SDK is installed separately by the owner.
