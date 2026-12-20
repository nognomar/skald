using Vortice.Vulkan;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// A scoped command recording view. Valid only during the renderer's callback.
/// </summary>
public ref struct VulkanFrame
{
    private readonly VulkanContext _context;
    private readonly VkCommandBuffer _commandBuffer;
    private VulkanGraphicsPipeline? _pipeline;

    internal VulkanFrame(VulkanContext context, VkCommandBuffer commandBuffer, VkFormat colorFormat)
    {
        _context = context;
        _commandBuffer = commandBuffer;
        ColorFormat = colorFormat;
    }

    public VkFormat ColorFormat
    {
        get;
    }

    public void BindPipeline(VulkanGraphicsPipeline pipeline)
    {
        ArgumentNullException.ThrowIfNull(pipeline);
        var handle = pipeline.GetHandle(_context, ColorFormat);
        _context.DeviceApi.vkCmdBindPipeline(_commandBuffer, VkPipelineBindPoint.Graphics, handle);
        _pipeline = pipeline;
    }

    public void Draw(uint vertexCount, uint instanceCount = 1, uint firstVertex = 0, uint firstInstance = 0)
    {
        if (_pipeline == null)
        {
            throw new InvalidOperationException("Bind a graphics pipeline before drawing.");
        }

        _pipeline.GetHandle(_context, ColorFormat);
        _context.DeviceApi.vkCmdDraw(_commandBuffer, vertexCount, instanceCount, firstVertex, firstInstance);
    }
}
