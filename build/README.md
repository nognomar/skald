# Shared build targets

This directory holds opt-in MSBuild build logic. Standalone automation remains
under scripts; generated build outputs remain under .build.

## Skald.Shaders.targets

Projects that own GLSL shaders explicitly declare Shader items and import this
target using the relative repository path:

```xml
<ItemGroup>
    <Shader Include="Shaders/example.vert;Shaders/example.frag" />
</ItemGroup>
<Import Project="../../../build/Skald.Shaders.targets" />
```

The import path above applies to projects at the same depth as Skald.Sandbox.
The target calls glslc with Vulkan 1.3 as the target environment during regular
builds, not IDE design-time builds. It emits SPIR-V under the project's
centralized intermediate directory and embeds each result with the logical
name RootNamespace.Shaders.Filename.Extension.spv. Shader filenames including
extensions must be unique within the consuming project; collisions fail the
build. Shader compilation currently runs on every regular build.

Set GlslcPath as an MSBuild property to override compiler resolution. Otherwise,
the target resolves glslc from VULKAN_SDK or PATH. Install external SDKs through
the project owner. Projects that do not import the target have no shader
compiler dependency.
