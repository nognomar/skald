# Vulkan rendering bootstrap

See [ADR 0006](../../../docs/decisions/0006-platform-and-vulkan.md) and the
[First Triangle milestone](../../../docs/milestones/first-triangle.md).

## Responsibilities

- VulkanContext owns instance, surface, physical-device selection, device and queue.
- VulkanSwapchain owns swapchain image views and presentation semaphores.
- VulkanRenderer owns the frame synchronization, one on-screen color pass,
  command recording, submission, and presentation.
- VulkanGraphicsPipeline owns a concrete graphics pipeline and layout created
  from caller-supplied SPIR-V and an optional VulkanVertexLayout.
- VulkanBuffer owns a buffer and its dedicated device memory. VulkanMemory selects
  memory types from actual requirements; it is not a general-purpose allocator.
- VulkanRenderer.CreateVertexBuffer uploads static data through a staging buffer
  on the graphics queue and waits for the copy before returning.
- VulkanFrame provides a scoped recording view during the synchronous callback.

The sandbox owns the demo shaders, vertex types and layouts, geometry, graphics
pipeline selection, clear color and draw commands. Its pipelines and buffers must
be disposed before the renderer; the renderer must be disposed before the window. See [ADR 0007](../../../docs/decisions/0007-rendering-and-shader-ownership.md).

## Diagnostics

VulkanRenderer receives a `Logger` from its owner, who keeps the logging runtime
alive until the renderer is disposed. Debug builds enable the Khronos validation
layer if it is installed and log warnings and errors of the Vulkan loader and
layers with their message type.

The native callback finds the logger of its instance through a handle in
`pUserData`. VulkanContext allocates the handle before `vkCreateInstance` and
releases it after `vkDestroyInstance`, also when construction fails. The callback
copies the message text and lets no managed exception reach native code. A
message longer than the limit of the logger is rejected and reported as a loss.

## Development prerequisites

The Vulkan backend builds without a shader compiler. To build the sandbox,
install the LunarG Vulkan SDK separately (the project owner manages installation).
It provides glslc and the Khronos validation layer for development diagnostics.
Restart the terminal or IDE after installation so VULKAN_SDK is visible.
The graphics driver supplies the Vulkan runtime.

Projects that own GLSL sources opt in to the shared
[shader build target](../../../build/README.md). The sandbox embeds its compiled
SPIR-V in its own assembly; the backend receives only SPIR-V bytes.

From the repository root:

```sh
dotnet restore SKALD.slnx
dotnet build SKALD.slnx -c Debug
dotnet run --project src/Tools/Skald.Sandbox/Skald.Sandbox.csproj
dotnet run --project src/Tools/Skald.Sandbox/Skald.Sandbox.csproj -- --frames 120
dotnet run --project src/Tools/Skald.Sandbox/Skald.Sandbox.csproj -- --scene generated-triangle --frames 120
```

The default `vertex-triangle` scene supplies the triangle through a vertex buffer.
The `generated-triangle` scene keeps the shader-generated First Triangle as a
regression check for pipelines without vertex input; both render identical images.

Each run writes a new log file to the `logs` directory next to the executable, in
addition to the console. Old files are not deleted. Entries of this backend have
the category `Rendering.Vulkan`, those of the sandbox `Sandbox`.

Ordinary builds and runs use the JIT. Native AOT is selected explicitly when
publishing and needs the C++ build tools of Visual Studio on Windows:

```powershell
dotnet publish src/Tools/Skald.Sandbox/Skald.Sandbox.csproj -c Release -r win-x64 -p:PublishAot=true
.build/publish/Skald.Sandbox/release_win-x64/Skald.Sandbox.exe --frames 120
```

The sandbox uses a single graphics/present queue, one in-flight frame, dynamic
rendering and synchronization2. It recreates the swapchain at resize and after
out-of-date/suboptimal results. Minimized windows skip rendering.

For a controlled Debug smoke run in PowerShell, temporarily isolate the application
from third-party implicit layers (the explicitly requested Khronos validation
layer remains enabled):

```powershell
$env:VK_LOADER_LAYERS_DISABLE = '~implicit~'
dotnet run --project src/Tools/Skald.Sandbox/Skald.Sandbox.csproj -- --frames 120
Remove-Item Env:VK_LOADER_LAYERS_DISABLE
```

Use a dedicated terminal for this check so existing environment overrides are
not affected. The frame limit only verifies that the requested number of frames
were presented; inspect diagnostic output for validation errors.

On the initial Windows development machine, a third-party overlay associated
with VK_LAYER_CHEATHAPPENSLAYER injected unsupported swapchain usage. Disabling
only that layer also eliminated the observed validation errors. The engine does
not automatically disable any layers or modify system settings.

Runtime verification and limitations are recorded in the First Triangle milestone.
