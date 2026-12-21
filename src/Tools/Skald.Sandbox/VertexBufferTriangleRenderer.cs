using System.Numerics;
using Skald.Rendering.Vulkan;
using Vortice.Vulkan;

namespace Skald.Sandbox;

/// <summary>
/// Draws the First Triangle image with positions and colors supplied through a vertex buffer.
/// </summary>
internal sealed class VertexBufferTriangleRenderer : ISandboxScene
{
    // Same positions and colors as the shader-generated triangle, so both scenes render identical images.
    private static readonly ColorVertex[] Vertices =
    [
        new(new Vector2(0.0f, -0.6f), new Vector3(1.0f, 0.2f, 0.2f)),
        new(new Vector2(0.6f, 0.6f), new Vector3(0.2f, 1.0f, 0.2f)),
        new(new Vector2(-0.6f, 0.6f), new Vector3(0.2f, 0.4f, 1.0f))
    ];

    private readonly byte[] _fragmentShader = SandboxShaders.Load("triangle.frag.spv");
    private readonly VulkanRenderer _renderer;
    private readonly VulkanBuffer _vertexBuffer;
    private readonly byte[] _vertexShader = SandboxShaders.Load("vertex_color.vert.spv");
    private VulkanGraphicsPipeline? _pipeline;

    public VertexBufferTriangleRenderer(VulkanRenderer renderer)
    {
        _renderer = renderer;
        _vertexBuffer = renderer.CreateVertexBuffer<ColorVertex>(Vertices);
        Console.WriteLine($"Vertex buffer: {_vertexBuffer.Size} bytes (allocation {_vertexBuffer.AllocationSize}), " +
                          $"memory: {_vertexBuffer.MemoryProperties}");
    }

    public void Dispose()
    {
        _pipeline?.Dispose();
        _pipeline = null;
        _vertexBuffer.Dispose();
    }

    public bool Draw(int width, int height)
    {
        return _renderer.Render(width, height, new VkClearValue(0.025f, 0.035f, 0.055f, 1f), Record);
    }

    private void Record(VulkanFrame frame)
    {
        if (_pipeline == null || _pipeline.ColorFormat != frame.ColorFormat)
        {
            _pipeline?.Dispose();
            _pipeline = null;
            _pipeline = _renderer.CreateGraphicsPipeline(frame.ColorFormat, _vertexShader, _fragmentShader,
                VkPrimitiveTopology.TriangleList, ColorVertex.Layout);
        }

        frame.BindPipeline(_pipeline);
        frame.BindVertexBuffer(_vertexBuffer);
        frame.Draw((uint)Vertices.Length);
    }
}
