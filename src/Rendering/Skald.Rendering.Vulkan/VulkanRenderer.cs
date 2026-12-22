using System.Runtime.InteropServices;
using Skald.Logging;
using Vortice.Vulkan;
using static Skald.Rendering.Vulkan.VulkanContext;
using static Vortice.Vulkan.Vulkan;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// Owns the Vulkan context, swapchain and single in-flight frame.
/// Use on the main thread; dispose consumer-owned pipelines and buffers before this renderer,
/// and dispose this renderer before destroying the native window.
/// </summary>
public sealed unsafe class VulkanRenderer : IDisposable
{
    private readonly VkCommandBuffer _commandBuffer;
    private readonly VkCommandPool _commandPool;
    private readonly VulkanContext _context;
    private readonly VkFence _frameFence;
    private readonly VkSemaphore _imageAvailable;
    private readonly VulkanSwapchain _swapchain;
    private bool _disposed;
    private bool _faulted;
    private bool _recording;
    private bool _recreate = true;
    private (int Width, int Height) _requestedSize;

    /// <summary>
    /// Creates the Vulkan instance and device. The logger also receives messages of the Vulkan validation layer and must
    /// stay usable until this renderer is disposed.
    /// </summary>
    public VulkanRenderer(string[] requiredExtensions, Func<nint, ulong> createSurface, Logger logger)
    {
        _context = new VulkanContext(requiredExtensions, createSurface, logger);
        _swapchain = new VulkanSwapchain(_context);
        try
        {
            var poolInfo = new VkCommandPoolCreateInfo
            {
                queueFamilyIndex = _context.QueueFamily,
                flags = VkCommandPoolCreateFlags.ResetCommandBuffer
            };
            Check(Device.vkCreateCommandPool(&poolInfo, out _commandPool), "Create command pool");

            var allocateInfo = new VkCommandBufferAllocateInfo
            {
                commandPool = _commandPool,
                level = VkCommandBufferLevel.Primary,
                commandBufferCount = 1
            };
            VkCommandBuffer commandBuffer;
            Check(Device.vkAllocateCommandBuffers(&allocateInfo, &commandBuffer), "Allocate command buffer");
            _commandBuffer = commandBuffer;
            Check(Device.vkCreateSemaphore(out _imageAvailable), "Create acquire semaphore");
            Check(Device.vkCreateFence(VkFenceCreateFlags.Signaled, out _frameFence), "Create frame fence");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    private VkDeviceApi Device => _context.DeviceApi;

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        if (_recording)
        {
            throw new InvalidOperationException("Cannot dispose the renderer while recording a frame.");
        }

        _disposed = true;
        try
        {
            Device.vkDeviceWaitIdle();
            _swapchain.Dispose();
            if (_frameFence.IsNotNull)
            {
                Device.vkDestroyFence(_frameFence);
            }

            if (_imageAvailable.IsNotNull)
            {
                Device.vkDestroySemaphore(_imageAvailable);
            }

            if (_commandPool.IsNotNull)
            {
                Device.vkDestroyCommandPool(_commandPool);
            }
        }
        finally
        {
            _context.Dispose();
        }
    }

    /// <summary>
    /// Creates a graphics pipeline. Without a vertex layout, the vertex shader must generate its
    /// vertices, for example from gl_VertexIndex.
    /// </summary>
    public VulkanGraphicsPipeline CreateGraphicsPipeline(VkFormat colorFormat,
        ReadOnlySpan<byte> vertexShader, ReadOnlySpan<byte> fragmentShader, VkPrimitiveTopology topology,
        VulkanVertexLayout? vertexLayout = null)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        return new VulkanGraphicsPipeline(_context, colorFormat, vertexShader, fragmentShader, topology, vertexLayout);
    }

    /// <summary>
    /// Creates a vertex buffer holding a copy of static vertex data, preferably in device-local memory.
    /// The upload uses a host-visible staging buffer on the graphics queue and completes before
    /// this method returns. Call outside frame recording.
    /// </summary>
    public VulkanBuffer CreateVertexBuffer<T>(ReadOnlySpan<T> vertices)
        where T : unmanaged
    {
        return CreateStaticBuffer(MemoryMarshal.AsBytes(vertices), VkBufferUsageFlags.VertexBuffer,
            VkPipelineStageFlags2.VertexAttributeInput, VkAccessFlags2.VertexAttributeRead);
    }

    /// <summary>
    /// Records one on-screen color pass synchronously. A recording failure faults this
    /// renderer; dispose it rather than retrying an acquired but unsubmitted frame.
    /// </summary>
    public bool Render(int width, int height, VkClearValue clearColor, Action<VulkanFrame> record)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(record);
        if (_recording || _faulted)
        {
            throw new InvalidOperationException("The renderer is recording a frame or is faulted.");
        }

        _recording = true;
        try
        {
            return RenderCore(width, height, clearColor, record);
        }
        catch
        {
            _faulted = true;
            throw;
        }
        finally
        {
            _recording = false;
        }
    }

    private VulkanBuffer CreateStaticBuffer(ReadOnlySpan<byte> data, VkBufferUsageFlags usage,
        VkPipelineStageFlags2 consumerStage, VkAccessFlags2 consumerAccess)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_recording || _faulted)
        {
            throw new InvalidOperationException("Cannot upload buffers while recording a frame or after a fault.");
        }

        if (data.IsEmpty)
        {
            throw new ArgumentException("Static buffer data must not be empty.", nameof(data));
        }

        var size = (ulong)data.Length;
        using var staging = new VulkanBuffer(_context, size, VkBufferUsageFlags.TransferSrc,
            VkMemoryPropertyFlags.HostVisible, VkMemoryPropertyFlags.HostCoherent);
        staging.Write(data);

        // Device-local memory is preferred, not assumed: any allowed memory type can be a copy target.
        var buffer = new VulkanBuffer(_context, size, usage | VkBufferUsageFlags.TransferDst,
            VkMemoryPropertyFlags.None, VkMemoryPropertyFlags.DeviceLocal);
        try
        {
            CopyBuffer(staging.GetHandle(_context), buffer.GetHandle(_context), size, consumerStage, consumerAccess);
        }
        catch
        {
            buffer.Dispose();
            throw;
        }

        return buffer;
    }

    /// <summary>
    /// Submits a one-time copy and waits for its completion, so the source may be released afterwards.
    /// The barrier makes the copied data visible to consumers submitted later to the same queue.
    /// </summary>
    private void CopyBuffer(VkBuffer source, VkBuffer destination, ulong size,
        VkPipelineStageFlags2 consumerStage, VkAccessFlags2 consumerAccess)
    {
        var allocateInfo = new VkCommandBufferAllocateInfo
        {
            commandPool = _commandPool,
            level = VkCommandBufferLevel.Primary,
            commandBufferCount = 1
        };
        VkCommandBuffer commandBuffer;
        Check(Device.vkAllocateCommandBuffers(&allocateInfo, &commandBuffer), "Allocate upload command buffer");
        VkFence fence = default;
        var pending = false;
        try
        {
            Check(Device.vkCreateFence(out fence), "Create upload fence");
            Check(Device.vkBeginCommandBuffer(commandBuffer, VkCommandBufferUsageFlags.OneTimeSubmit),
                "Begin upload command buffer");

            var region = new VkBufferCopy
            {
                size = size
            };
            Device.vkCmdCopyBuffer(commandBuffer, source, destination, 1, &region);

            var barrier = new VkBufferMemoryBarrier2
            {
                srcStageMask = VkPipelineStageFlags2.Transfer,
                srcAccessMask = VkAccessFlags2.TransferWrite,
                dstStageMask = consumerStage,
                dstAccessMask = consumerAccess,
                srcQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
                dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
                buffer = destination,
                offset = 0,
                size = VK_WHOLE_SIZE
            };
            var dependency = new VkDependencyInfo
            {
                bufferMemoryBarrierCount = 1,
                pBufferMemoryBarriers = &barrier
            };
            Device.vkCmdPipelineBarrier2(commandBuffer, &dependency);
            Check(Device.vkEndCommandBuffer(commandBuffer), "End upload command buffer");

            var command = new VkCommandBufferSubmitInfo
            {
                commandBuffer = commandBuffer,
                deviceMask = 1
            };
            var submit = new VkSubmitInfo2
            {
                commandBufferInfoCount = 1,
                pCommandBufferInfos = &command
            };
            Check(Device.vkQueueSubmit2(_context.Queue, 1, &submit, fence), "Submit buffer upload");
            pending = true;
            Check(Device.vkWaitForFences(fence, true, ulong.MaxValue), "Wait for buffer upload");
            pending = false;
        }
        finally
        {
            if (pending)
            {
                // Do not free the command buffer or the copy source while the copy may still execute.
                Device.vkDeviceWaitIdle();
            }

            if (fence.IsNotNull)
            {
                Device.vkDestroyFence(fence);
            }

            Device.vkFreeCommandBuffers(_commandPool, commandBuffer);
        }
    }

    private bool RenderCore(int width, int height, VkClearValue clearColor, Action<VulkanFrame> record)
    {
        if (width <= 0 || height <= 0)
        {
            _recreate = true;
            return false;
        }

        if (_recreate || _requestedSize != (width, height))
        {
            Check(Device.vkDeviceWaitIdle(), "Wait before recreating swapchain");
            if (!_swapchain.Recreate(width, height))
            {
                _recreate = true;
                return false;
            }

            _requestedSize = (width, height);
            _recreate = false;
        }

        Check(Device.vkWaitForFences(_frameFence, true, ulong.MaxValue), "Wait for frame fence");

        var acquire = Device.vkAcquireNextImageKHR(_swapchain.Handle, 16_000_000, _imageAvailable, default, out var imageIndex);
        if (acquire is VkResult.Timeout or VkResult.NotReady)
        {
            return false;
        }

        if (acquire == VkResult.ErrorOutOfDateKHR)
        {
            _recreate = true;
            return false;
        }

        if (acquire != VkResult.SuboptimalKHR)
        {
            Check(acquire, "Acquire swapchain image");
        }

        RecordCommands(imageIndex, clearColor, record);

        var wait = new VkSemaphoreSubmitInfo
        {
            semaphore = _imageAvailable,
            stageMask = VkPipelineStageFlags2.ColorAttachmentOutput
        };
        var signal = new VkSemaphoreSubmitInfo
        {
            semaphore = _swapchain.GetPresentationSemaphore(imageIndex),
            stageMask = VkPipelineStageFlags2.AllCommands
        };
        var command = new VkCommandBufferSubmitInfo
        {
            commandBuffer = _commandBuffer,
            deviceMask = 1
        };
        var submit = new VkSubmitInfo2
        {
            waitSemaphoreInfoCount = 1,
            pWaitSemaphoreInfos = &wait,
            signalSemaphoreInfoCount = 1,
            pSignalSemaphoreInfos = &signal,
            commandBufferInfoCount = 1,
            pCommandBufferInfos = &command
        };

        // Reset only once a frame is ready to submit.
        Check(Device.vkResetFences(_frameFence), "Reset frame fence");
        Check(Device.vkQueueSubmit2(_context.Queue, 1, &submit, _frameFence), "Submit frame");

        var present = Device.vkQueuePresentKHR(_context.Queue, _swapchain.GetPresentationSemaphore(imageIndex), _swapchain.Handle, imageIndex);
        if (present is VkResult.ErrorOutOfDateKHR or VkResult.SuboptimalKHR)
        {
            _recreate = true;
            return present == VkResult.SuboptimalKHR;
        }
        else
        {
            Check(present, "Present frame");
            _recreate = acquire == VkResult.SuboptimalKHR;
        }

        return true;
    }

    private void RecordCommands(uint index, VkClearValue clearColor, Action<VulkanFrame> record)
    {
        Check(Device.vkResetCommandBuffer(_commandBuffer, 0), "Reset command buffer");
        Check(Device.vkBeginCommandBuffer(_commandBuffer, VkCommandBufferUsageFlags.OneTimeSubmit), "Begin command buffer");

        Transition(index, VkImageLayout.Undefined, VkImageLayout.ColorAttachmentOptimal,
            VkPipelineStageFlags2.ColorAttachmentOutput, VkAccessFlags2.None,
            VkPipelineStageFlags2.ColorAttachmentOutput, VkAccessFlags2.ColorAttachmentWrite);

        var attachment = new VkRenderingAttachmentInfo
        {
            imageView = _swapchain.GetView(index),
            imageLayout = VkImageLayout.ColorAttachmentOptimal,
            loadOp = VkAttachmentLoadOp.Clear,
            storeOp = VkAttachmentStoreOp.Store,
            clearValue = clearColor
        };
        var rendering = new VkRenderingInfo
        {
            renderArea = new VkRect2D(0, 0, _swapchain.Extent.width, _swapchain.Extent.height),
            layerCount = 1,
            colorAttachmentCount = 1,
            pColorAttachments = &attachment
        };
        Device.vkCmdBeginRendering(_commandBuffer, &rendering);
        Device.vkCmdSetViewport(_commandBuffer, 0, new VkViewport(_swapchain.Extent));
        Device.vkCmdSetScissor(_commandBuffer, 0, rendering.renderArea);
        record(new VulkanFrame(_context, _commandBuffer, _swapchain.ColorFormat));
        Device.vkCmdEndRendering(_commandBuffer);

        Transition(index, VkImageLayout.ColorAttachmentOptimal, VkImageLayout.PresentSrcKHR,
            VkPipelineStageFlags2.ColorAttachmentOutput, VkAccessFlags2.ColorAttachmentWrite,
            VkPipelineStageFlags2.None, VkAccessFlags2.None);

        Check(Device.vkEndCommandBuffer(_commandBuffer), "End command buffer");
    }

    private void Transition(uint index, VkImageLayout oldLayout, VkImageLayout newLayout,
        VkPipelineStageFlags2 sourceStage, VkAccessFlags2 sourceAccess,
        VkPipelineStageFlags2 destinationStage, VkAccessFlags2 destinationAccess)
    {
        var barrier = new VkImageMemoryBarrier2
        {
            srcStageMask = sourceStage,
            srcAccessMask = sourceAccess,
            dstStageMask = destinationStage,
            dstAccessMask = destinationAccess,
            oldLayout = oldLayout,
            newLayout = newLayout,
            srcQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
            dstQueueFamilyIndex = VK_QUEUE_FAMILY_IGNORED,
            image = _swapchain.GetImage(index),
            subresourceRange = VulkanSwapchain.ColorRange()
        };
        var dependency = new VkDependencyInfo
        {
            imageMemoryBarrierCount = 1,
            pImageMemoryBarriers = &barrier
        };
        Device.vkCmdPipelineBarrier2(_commandBuffer, &dependency);
    }
}
