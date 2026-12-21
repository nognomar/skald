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
    private ulong _boundVertexBindings;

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

    /// <summary>
    /// Binds a vertex buffer to a vertex input binding. The buffer must have been created for
    /// vertex input and must stay alive until the frame has completed on the GPU.
    /// </summary>
    public void BindVertexBuffer(VulkanBuffer buffer, ulong offset = 0, uint binding = 0)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        var handle = buffer.GetHandle(_context);
        if ((buffer.Usage & VkBufferUsageFlags.VertexBuffer) == 0)
        {
            throw new ArgumentException("The buffer was not created for vertex input.", nameof(buffer));
        }

        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(offset, buffer.Size);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(binding, Math.Min(_context.Limits.maxVertexInputBindings, sizeof(ulong) * 8));

        _context.DeviceApi.vkCmdBindVertexBuffers(_commandBuffer, binding, new Span<VkBuffer>(ref handle), new Span<ulong>(ref offset));
        _boundVertexBindings |= 1ul << (int)binding;
    }

    public void Draw(uint vertexCount, uint instanceCount = 1, uint firstVertex = 0, uint firstInstance = 0)
    {
        if (_pipeline == null)
        {
            throw new InvalidOperationException("Bind a graphics pipeline before drawing.");
        }

        _pipeline.GetHandle(_context, ColorFormat);
        if (_pipeline.VertexLayout != null)
        {
            foreach (var binding in _pipeline.VertexLayout.Bindings)
            {
                if (binding.binding >= sizeof(ulong) * 8 || (_boundVertexBindings & (1ul << (int)binding.binding)) == 0)
                {
                    throw new InvalidOperationException($"Bind a vertex buffer to binding {binding.binding} before drawing.");
                }
            }
        }

        _context.DeviceApi.vkCmdDraw(_commandBuffer, vertexCount, instanceCount, firstVertex, firstInstance);
    }
}
