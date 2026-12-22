# Milestone 2: First Cube

**Status:** In progress - step 3.1 verified on Windows; ready to resume step 3.2 after completing [Runtime Infrastructure](runtime-infrastructure.md).

## Goal

Extend the verified First Triangle foundation to render real 3D indexed mesh
geometry. Display colored cubes in perspective, rotated using elapsed time,
with correct depth occlusion and stable proportions after resize. Demonstrate
multiple instances of the same GPU geometry with independent transforms.

This is the first increment of the 3D rendering stage in the
[roadmap](../roadmap.md), not the entire stage. Textures, materials, and
lighting remain subsequent increments.

## Baseline and decisions

- [First Triangle](first-triangle.md) established SDL3, Vulkan 1.3, dynamic
  rendering, synchronization2, shader compilation, frame lifecycle, resize
  handling, and Windows validation. Keep these paths working.
- [ADR 0006](../decisions/0006-platform-and-vulkan.md) establishes the
  platform and graphics technology stack.
- [ADR 0007](../decisions/0007-rendering-and-shader-ownership.md) separates
  Vulkan infrastructure from Sandbox demo content and shader ownership.
- [ADR 0008](../decisions/0008-spatial-coordinate-conventions.md) establishes
  coordinate and math conventions.
- The existing renderer uses one graphics/present queue and one in-flight
  frame. Keep this model unless a concrete requirement demands otherwise.
- Add concrete GPU buffer/image resources and a minimal memory-management
  mechanism. No external memory allocator dependency or custom suballocator
  is needed for this milestone. Use a staging upload path over the existing
  graphics queue for static geometry; avoid assuming a particular memory type
  is available on every device.
- Use System.Numerics, a minimal Transform and a perspective camera. Pass
  one composed MVP matrix per draw via push constants, avoiding descriptor
  sets or uniform-buffer infrastructure until needed.
- Preserve the current dependency direction: Skald.Rendering.Vulkan owns
  reusable native resources and commands; Sandbox owns demo geometry,
  shaders, colors, transforms, and the drawing scenario. Do not bake cube
  dimensions, vertex layout, draw counts, or a particular scene into the
  backend. Place reusable math/camera types where their responsibility
  warrants; do not invent projects or interfaces without a current need.

## Implementation sequence

Work backward from the final visible result. Each step has a small, observable
exit condition and should be verified before the next one starts. The owner
controls the Git index and commits; agents do not commit.

### 3.1 GPU buffers and vertex input

- [x] Implement explicit ownership of VkBuffer and its bound VkDeviceMemory,
  including failure cleanup. Select memory types from actual requirements
  and property flags; track allocation sizes, mapping and CPU/GPU visibility.
- [x] Implement the minimum staging upload path for static geometry using
  the existing graphics queue. Handle non-coherent memory correctly if used;
  synchronize copy completion and subsequent vertex/index access. Do not
  release staging memory while a copy references it.
- [x] Extend pipeline creation with explicit vertex binding/attribute
  descriptions and the frame API with vertex-buffer binding. Keep pipelines
  that generate vertices in shaders working without vertex input.
- [x] Exercise the new path with the existing colored triangle, but provide
  its positions and colors through a Vertex Buffer rather than gl_VertexIndex
  lookup. Keep demo-specific types and shader data with the consumer.

**Exit:** The triangle renders correctly on Windows through a real Vertex Buffer;
the existing shader-generated triangle remains a regression check.

### 3.2 Indexed rendering

- [ ] Support index-buffer usage and binding with a matching index format.
- [ ] Add indexed draw commands, with explicit counts and offsets from the
  caller. Validate input and buffer lifetime where practical.
- [ ] Render a rectangle from four vertices and six indices.

**Exit:** The expected rectangle is drawn through indexed geometry; the
non-indexed triangle path still works.

### 3.3 Spatial math and perspective camera

- [ ] Establish a minimal Transform (position, quaternion rotation, scale)
  and Model Matrix using System.Numerics.
- [ ] Establish a minimal perspective camera with position, orientation,
  vertical FOV, near/far distances, and View/Projection matrices.
- [ ] Implement and test the conventions in ADR 0008, including matrix
  composition, identity/default orientation, perspective and depth range.
  Use actual drawable width/height for aspect ratio, and handle zero extent.
- [ ] Resolve and document the single Vulkan Y correction mechanism and
  verify winding/culling conventions. Keep world coordinates independent
  of the graphics backend.

**Exit:** Deterministic math checks pass for known model, view, projection,
and composition cases, including translation and non-symmetric transforms.

### 3.4 MVP push constants

- [ ] Extend pipeline layout creation and the recording API to support the
  required push constant range and shader stages. Keep existing pipelines
  with no push constants valid.
- [ ] Compose Model * View * Projection on CPU and upload one 64-byte MVP
  per draw. Check limits, ranges, layout, and CPU/shader matrix agreement.
- [ ] Use a vertex shader that transforms actual 3D positions from the
  Vertex Buffer. Verify visible rotation and translation using the agreed
  coordinate conventions.

**Exit:** Geometry moves, rotates and projects correctly with consumer-supplied
transforms; changing frame rate does not change angular speed.

### 3.5 Depth attachment

- [ ] Add minimal Vulkan image resource ownership for a depth attachment:
  image, bound memory, and image view, with safe cleanup.
- [ ] Select a supported depth format, configure dynamic-rendering depth
  attachment and compatible pipeline depth state, and use correct image
  layouts, access/stage synchronization, and per-frame clearing.
- [ ] Recreate depth resources with drawable extent changes; do not reuse or
  destroy them while GPU work is pending. Skip non-drawable/minimized extents.
- [ ] Preserve the existing color-only rendering path.

**Exit:** Render overlapping geometry in both draw orders and verify that
visible surfaces are determined by depth, not submission order. Verify
resize, minimize, restore, and cleanup with validation enabled.

### 3.6 First Cube

- [ ] Define Sandbox cube geometry: 24 vertices (four per face, allowing
  independent face colors), 36 indices, 12 triangles. Use position and color
  attributes; do not introduce normals, UVs, or missing asset systems yet.
- [ ] Draw a cube through the vertex/index buffer and depth path using a
  perspective camera. Drive rotation from elapsed frame time.
- [ ] Draw at least two instances of the same GPU geometry using independent
  MVP matrices and transforms. Demonstrate correct overlap and perspective.
- [ ] Verify the final result visually and with runtime smoke tests. Preserve
  the prior triangle as a regression scenario (the exact executable mode
  or test entry point can be chosen during implementation).

**Exit:** Colored 3D cubes render in perspective, rotate independently, and
remain correctly occluded and proportioned while the window is resized.

## Acceptance criteria

| Check                   | Expected result                                                                                                                        |
|-------------------------|----------------------------------------------------------------------------------------------------------------------------------------|
| Builds and dependencies | Debug and Release build using the root SDK and .build layout; backend remains independently buildable without glslc.                   |
| Geometry                | Real CPU-uploaded GPU vertex/index data; no cube geometry hard-coded in shaders or backend.                                            |
| Transform math          | Known deterministic results for position, rotation, scale, view and perspective; CPU/shader layout and clip conventions verified.      |
| Time                    | Rotation derives from elapsed time rather than frame count.                                                                            |
| Multiple objects        | At least two cubes share geometry resources and have independent transforms.                                                           |
| Depth                   | Overlap test produces correct visible surfaces in either draw order.                                                                   |
| Window lifecycle        | Resize, minimize, restore and close complete correctly; projection uses actual aspect and depth extent matches drawable extent.        |
| Resource lifetime       | No premature releases, leaks, invalid handles or unhandled partially initialized states in exercised paths.                            |
| Diagnostics             | Inspect Debug Khronos validation output for the exercised paths; test with implicit overlays isolated as documented by First Triangle. |
| Regression              | Previous triangle rendering and frame/presentation behavior remain valid; generated SPIR-V stays in the owning project.                |

Use the skald-dotnet and skald-verify skills. Run applicable builds, math checks,
shader validation, and runtime smoke/lifecycle checks. Record actual evidence
and limitations in this document; do not mark completed steps on the basis
of an implementation or a build alone. Windows is the initial verification
environment; Native AOT and additional platforms remain separate questions.

## Open implementation choices

- Choose concrete API shapes for buffer creation/upload, vertex layout, and
  depth compatibility based on existing code; keep contracts small.
- Select actual supported memory types and depth format at runtime.
- Decide the exact viewport/projection Y correction and demonstrate the
  corresponding winding convention with tests.
- Choose the smallest useful way to retain previous demo regression checks.

Discuss any new material technology choice or external dependency with the
owner before adoption.

## Non-goals

No textures, material system, lighting, shadows, PBR, model import, ECS,
scene graph, render graph, generalized graphics backend, general-purpose
memory allocator, dedicated transfer/render threads, multiple in-flight
frames, or full asset pipeline. Do not start later 3D increments in this
milestone.

## Implementation evidence

### 3.1 GPU buffers and vertex input

Verified on Windows x64, NVIDIA GeForce RTX 4080 SUPER (driver Vulkan 1.4.357),
.NET SDK 11.0.101, Vulkan SDK 1.4.370.0.

Implementation choices:

- VulkanBuffer owns one VkBuffer and one dedicated VkDeviceMemory allocation,
  records requested and allocated sizes, usage, and the selected memory
  properties, and releases partially created state on failure. VulkanMemory
  selects the first allowed memory type with the required flags, preferring
  one that also has the preferred flags.
- VulkanRenderer.CreateVertexBuffer copies static data through a host-visible
  staging buffer (coherent preferred; otherwise flushed) into a buffer that
  prefers, but does not require, device-local memory. The one-time copy runs on
  the existing graphics queue with a transfer-to-vertex-input buffer barrier;
  the call waits on a fence before releasing the staging buffer. Uploads are
  rejected during frame recording.
- VulkanVertexLayout carries caller-defined binding/attribute descriptions,
  rejects duplicate or dangling declarations, and is checked against device
  vertex input limits and vertex-buffer format support when a pipeline is
  created. Pipelines without a layout keep an empty vertex input state.
- VulkanFrame.BindVertexBuffer checks ownership, usage, offset and binding; Draw
  rejects a pipeline whose declared bindings have not been bound in the frame.
- The sandbox owns ColorVertex, its layout, the vertex_color.vert shader and the
  triangle data. `--scene vertex-triangle` (default) uses the vertex buffer;
  `--scene generated-triangle` retains the shader-generated regression path.

Checks:

- Debug and Release solution builds passed with no warnings. The Vulkan project
  also built with VULKAN_SDK unset and an invalid GlslcPath.
- All three SPIR-V modules passed spirv-val (Vulkan 1.3) in both configurations.
- With implicit layers isolated as documented by First Triangle, Debug (validation enabled) and Release presented 120 frames for each scene and
  exited with code 0. No Khronos validation messages were reported; only the
  known loader messages about stale OBS registrations and disabled layers.
- The 60-byte vertex buffer (64-byte allocation) was placed in DeviceLocal
  memory. Screenshot layer captures of frame 1 for both scenes matched the
  First Triangle baseline byte-for-byte (SHA-256
  EEC5E2459F8558CE02390B957C3EDCE49A439E9D6A0AB5609EEEC538C2939D2D).
- A Debug lifecycle probe for each scene resized the window to 924x601 drawable
  pixels, minimized, restored and closed it, exiting with code 0 (149 and 144
  frames) without validation messages.
- Invalid scene or frame arguments exit with code 2.
- Folder-based whitespace verification passed. Solution style verification ran;
  it reported only informational suggestions (primary constructors, collection
  expressions, a readonly ref-struct member) that match existing code patterns.

Limitations:

- Runs with VK_KHRONOS_VALIDATION_VALIDATE_SYNC=true reported nothing, but a
  probe with the upload barrier deliberately removed also reported nothing.
  Synchronization validation coverage of the upload path is therefore
  unconfirmed; the barrier is based on the specification's requirements.
- The non-coherent staging flush path did not run on this device, which offers
  host-coherent memory. Upload failure paths were not exercised at runtime.
- No automated unit tests were added: the repository has no test project or
  test framework, and adding one requires the owner's approval.
