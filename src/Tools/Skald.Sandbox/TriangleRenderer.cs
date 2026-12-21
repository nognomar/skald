using Skald.Rendering.Vulkan;
using Vortice.Vulkan;

namespace Skald.Sandbox;

/// <summary>
/// Draws the First Triangle with vertices generated in the shader from gl_VertexIndex.
/// Retained as a regression check for pipelines without vertex input.
/// </summary>
internal sealed class TriangleRenderer(VulkanRenderer renderer) : ISandboxScene
{
    private readonly byte[] _fragmentShader = SandboxShaders.Load("triangle.frag.spv");
    private readonly byte[] _vertexShader = SandboxShaders.Load("triangle.vert.spv");
    private VulkanGraphicsPipeline? _pipeline;

    public void Dispose()
    {
        _pipeline?.Dispose();
        _pipeline = null;
    }

    public bool Draw(int width, int height)
    {
        return renderer.Render(width, height, new VkClearValue(0.025f, 0.035f, 0.055f), Record);
    }

    private void Record(VulkanFrame frame)
    {
        if (_pipeline == null || _pipeline.ColorFormat != frame.ColorFormat)
        {
            _pipeline?.Dispose();
            _pipeline = null;
            _pipeline = renderer.CreateGraphicsPipeline(frame.ColorFormat, _vertexShader, _fragmentShader,
                VkPrimitiveTopology.TriangleList);
        }

        frame.BindPipeline(_pipeline);
        frame.Draw(3);
    }
}
