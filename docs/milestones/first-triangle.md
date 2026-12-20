# Milestone 1: First Triangle

**Status:** Complete on Windows with the verification conditions below.

## Goal

Create the smallest working SKALD desktop application that displays a triangle through Vulkan. Establish the practical platform and GPU interaction boundaries, demonstrate the resource lifetime and frame lifecycle, and leave an executable foundation for the first 3D scene.

This milestone covers the Platform and Rendering bootstrap stages of the [roadmap](../roadmap.md). The current Windows development environment is the initial verification environment; additional supported operating systems are not yet committed.

## 1. Resolve enabling decisions

The owner approved [ADR 0006](../decisions/0006-platform-and-vulkan.md): SDL3 via ppy.SDL3-CS, Vortice.Vulkan, Vulkan 1.3, GLSL and offline SPIR-V compilation. Windows JIT execution has been verified; Native AOT and other platforms remain unverified.

- [x] Evaluate window creation, event processing, and Vulkan surface integration options. Prefer the smallest sufficient solution with an acceptable license, deployment model, and maintenance burden.
- [x] Evaluate existing C# Vulkan bindings against the cost and risks of maintaining our own. Check API coverage, loading and dispatch strategy, ABI correctness, and .NET 11/Native AOT compatibility where relevant.
- [x] Agree on the initial Vulkan version and required device capabilities, along with shader authoring and compilation tooling. Avoid optional features not needed by the milestone.
- [x] Record approved choices in the [decision log](../decisions/README.md) before adding dependencies or adopting major architectural changes.

## 2. Platform bootstrap

- [x] Create only the projects needed for the milestone, using the root solution and shared build settings. Remove the temporary Dummy project when a real project replaces it.
- [x] Open a desktop window, process operating-system events, handle close requests, and provide framebuffer size and state information needed by rendering.
- [x] Provide elapsed frame time from a monotonic source. Establish the minimum application loop and explicit ownership of its lifetime.
- [x] Support orderly termination after initialization succeeds or fails. Add useful diagnostics for failures.

## 3. Vulkan bootstrap

- [x] Load Vulkan and establish instance and device dispatch as required by the chosen binding approach.
- [x] Create the Vulkan instance and window surface. Enable validation and diagnostic reporting in an appropriate development configuration when available.
- [x] Select a physical device that meets the required graphics and presentation capabilities, then create the logical device and necessary queues.
- [x] Create a swapchain and required image resources. Respect the surface capabilities and actual framebuffer extent.
- [x] Define and implement explicit ownership and cleanup of native handles, including partially initialized state.

## 4. First rendering loop

- [x] Prepare minimal vertex and fragment shaders using the agreed shader toolchain. Create the pipeline and only the GPU resources needed for a triangle.
- [x] Acquire a swapchain image, record commands, submit rendering, and present using valid CPU/GPU synchronization and image/resource lifetimes.
- [x] Handle resize, minimize, restore, and relevant swapchain lifecycle results. Avoid drawing to a zero-size framebuffer and avoid destroying resources still in use by the GPU.
- [x] Shut down cleanly without leaking or using disposed native resources. Keep the implementation scoped to the verified requirements rather than designing a multi-backend renderer.

## Implementation evidence

Verified on Windows x64, NVIDIA GeForce RTX 4080 SUPER, .NET SDK 11.0.101,
Vulkan SDK 1.4.370.0. Package restore succeeded using the local NuGet cache.

- Debug and Release solution rebuilds succeeded with GLSL compilation, embedded
  SPIR-V resources, and the shared .build output layout.
- Both SPIR-V modules passed spirv-val with target environment Vulkan 1.3.
- Debug (Khronos validation enabled) and Release each presented 120 frames and
  exited successfully. A Vulkan screenshot layer capture of frame 1 was visually
  inspected and showed the expected colored triangle.
- A Debug lifecycle probe resized the window from 1280x720 to 924x601 drawable
  pixels, minimized, restored and closed it. It presented 110 frames and exited
  with code 0. No Vulkan validation errors occurred in the isolated runs.
- Before the SDK was installed, a startup probe reached swapchain creation
  and failed on a missing shader resource, reporting the failure and exiting
  through native cleanup. Invalid command-line arguments also fail with code 2.
- Folder-based dotnet format whitespace passed. Solution-based whitespace/style
  verification was blocked by denied build-host named-pipe access; Rider member
  layout was reviewed manually.

### Rendering ownership refactor (ADR 0007)

The demo now owns its shaders, pipeline selection and draw commands in
Skald.Sandbox. The backend owns frame and presentation infrastructure.
After relocation:

- The Vulkan project rebuilt independently with VULKAN_SDK unset for MSBuild
  and a deliberately invalid GlslcPath. The backend assembly contained no
  embedded demo shader resources; the sandbox contained both SPIR-V resources.
- Debug and Release full solution rebuilds passed; both presented 120 frames.
  Both shaders passed spirv-val in each configuration.
- The screenshot layer capture of frame 1 matched the pre-refactor PPM
  byte-for-byte (SHA-256 EEC5E2459F8558CE02390B957C3EDCE49A439E9D6A0AB5609EEEC538C2939D2D).
- The Debug lifecycle probe resized, minimized, restored and closed the
  window, presenting 142 frames and exiting with code 0.
- An isolated callback-failure probe propagated the exception and rejected a
  subsequent frame on the faulted renderer before cleaning up successfully.
- No Khronos validation errors occurred in these isolated Debug runs.
- Folder-based whitespace verification passed; solution-based style verification
  was still blocked by build-host named-pipe access.

### Verification conditions and limitations

Third-party implicit Vulkan layers on the development machine interfere with
swapchain requests. With the default layers enabled, validation reported
unexpected storage-image usage added to an sRGB swapchain, despite the engine
requesting only color-attachment usage. The 12-frame default-layer probe still
presented frames, but logged seven validation errors. Disabling only
VK_LAYER_CHEATHAPPENSLAYER eliminated those validation errors in a targeted
three-frame probe. Overwolf loader warnings/errors and stale OBS registrations
are separate environment issues.

For the main verification runs, set VK_LOADER_LAYERS_DISABLE to ~implicit~ for
the test process only. This leaves the explicitly requested Khronos validation
layer enabled. No global loader or registry settings were modified. See the
[rendering README](../../src/Rendering/Skald.Rendering.Vulkan/README.md) for
reproduction commands. Native AOT, Linux, other GPUs, and separate graphics and
presentation queue families are outside the verified scope.

## Acceptance criteria

| Check            | Expected result                                                                                                                                                               |
|------------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Build            | The real application builds in Debug and Release using the root SDK and shared `.build/` output layout.                                                                       |
| Launch           | A window opens and its title bar, close button, and event processing remain responsive.                                                                                       |
| Rendering        | A visible triangle is presented through Vulkan continuously while the window is drawable.                                                                                     |
| Lifecycle        | Resize, minimize, restore, and close complete without a crash or hang; rendering resumes correctly after restoration.                                                         |
| Diagnostics      | No Vulkan validation errors occur during the exercised startup, frame rendering, and shutdown paths. Report validation availability and any known warnings or untested paths. |
| Failure handling | An initialization failure is reported clearly and resources already acquired are cleaned up. Exercise a relevant failure path where practical.                                |
| Verification     | Run the applicable automated checks and record actual runtime smoke-test evidence and limitations using `skald-verify`.                                                       |

Native AOT publishing is not a completion requirement unless the approved interop choice or milestone scope explicitly makes it one. Do not claim AOT compatibility beyond the checks actually performed.

## Non-goals

No ECS, renderer abstraction for hypothetical alternative backends, resource streaming, asset pipeline, scene graph, lighting, input action system, or job system is required for First Triangle. Keep the platform and Vulkan boundaries small and evolve them in response to the next milestone.
