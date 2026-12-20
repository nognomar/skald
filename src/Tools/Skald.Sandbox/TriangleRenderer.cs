using Skald.Rendering.Vulkan;
using Vortice.Vulkan;

namespace Skald.Sandbox;

internal sealed class TriangleRenderer : IDisposable
{
    private readonly byte[] _fragmentShader = LoadShader("triangle.frag.spv");
    private readonly VulkanRenderer _renderer;
    private readonly byte[] _vertexShader = LoadShader("triangle.vert.spv");
    private VulkanGraphicsPipeline? _pipeline;

    public TriangleRenderer(VulkanRenderer renderer)
    {
        _renderer = renderer;
    }

    public void Dispose()
    {
        _pipeline?.Dispose();
        _pipeline = null;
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
                VkPrimitiveTopology.TriangleList);
        }

        frame.BindPipeline(_pipeline);
        frame.Draw(3);
    }

    private static byte[] LoadShader(string name)
    {
        using var stream = typeof(TriangleRenderer).Assembly.GetManifestResourceStream($"Skald.Sandbox.Shaders.{name}")
                           ?? throw new InvalidOperationException($"Missing embedded shader {name}. Build with the Vulkan SDK installed.");
        var bytes = new byte[checked((int)stream.Length)];
        stream.ReadExactly(bytes);
        return bytes;
    }
}
