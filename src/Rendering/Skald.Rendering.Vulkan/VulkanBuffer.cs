using Vortice.Vulkan;
using static Skald.Rendering.Vulkan.VulkanContext;
using static Vortice.Vulkan.Vulkan;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// Owns a Vulkan buffer and its dedicated, bound device memory. Dispose before its renderer.
/// Do not dispose a buffer referenced by a frame that is still being recorded.
/// </summary>
public sealed unsafe class VulkanBuffer : IDisposable
{
    private readonly VulkanContext _context;
    private VkBuffer _buffer;
    private VkDeviceMemory _memory;

    internal VulkanBuffer(VulkanContext context, ulong size, VkBufferUsageFlags usage,
        VkMemoryPropertyFlags requiredMemory, VkMemoryPropertyFlags preferredMemory)
    {
        ArgumentOutOfRangeException.ThrowIfZero(size);
        _context = context;
        Size = size;
        Usage = usage;

        try
        {
            var createInfo = new VkBufferCreateInfo
            {
                size = size,
                usage = usage,
                sharingMode = VkSharingMode.Exclusive
            };
            Check(Device.vkCreateBuffer(&createInfo, out _buffer), "Create buffer");
            Device.vkGetBufferMemoryRequirements(_buffer, out var requirements);
            _memory = VulkanMemory.Allocate(context, requirements, requiredMemory, preferredMemory, out var properties);
            MemoryProperties = properties;
            AllocationSize = requirements.size;
            Check(Device.vkBindBufferMemory(_buffer, _memory, 0), "Bind buffer memory");
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    /// <summary>The usable size requested by the caller, in bytes.</summary>
    public ulong Size
    {
        get;
    }

    /// <summary>The size of the dedicated memory allocation, which may exceed <see cref="Size" />.</summary>
    public ulong AllocationSize
    {
        get;
    }

    public VkBufferUsageFlags Usage
    {
        get;
    }

    /// <summary>The property flags of the selected memory type.</summary>
    public VkMemoryPropertyFlags MemoryProperties
    {
        get;
    }

    public bool IsHostVisible => (MemoryProperties & VkMemoryPropertyFlags.HostVisible) != 0;
    public bool IsHostCoherent => (MemoryProperties & VkMemoryPropertyFlags.HostCoherent) != 0;

    private VkDeviceApi Device => _context.DeviceApi;

    public void Dispose()
    {
        if (_buffer.IsNull && _memory.IsNull)
        {
            return;
        }

        // Resource destruction is infrequent; do not destroy a buffer in use by the GPU.
        Device.vkDeviceWaitIdle();
        if (_buffer.IsNotNull)
        {
            Device.vkDestroyBuffer(_buffer);
            _buffer = default;
        }

        if (_memory.IsNotNull)
        {
            Device.vkFreeMemory(_memory);
            _memory = default;
        }
    }

    internal VkBuffer GetHandle(VulkanContext context)
    {
        ObjectDisposedException.ThrowIf(_buffer.IsNull, this);
        if (!ReferenceEquals(_context, context))
        {
            throw new InvalidOperationException("The buffer belongs to a different renderer.");
        }

        return _buffer;
    }

    /// <summary>
    /// Copies data to the start of host-visible memory and makes it available to the device.
    /// The caller must ensure the GPU is not accessing the buffer.
    /// </summary>
    internal void Write(ReadOnlySpan<byte> data)
    {
        ObjectDisposedException.ThrowIf(_buffer.IsNull, this);
        if (!IsHostVisible)
        {
            throw new InvalidOperationException("The buffer memory is not host-visible.");
        }

        if ((ulong)data.Length > Size)
        {
            throw new ArgumentException("The data exceeds the buffer size.", nameof(data));
        }

        void* mapped;
        Check(Device.vkMapMemory(_memory, 0, VK_WHOLE_SIZE, 0, &mapped), "Map buffer memory");
        try
        {
            data.CopyTo(new Span<byte>(mapped, data.Length));
            if (!IsHostCoherent)
            {
                // The whole mapped range satisfies nonCoherentAtomSize alignment.
                var range = new VkMappedMemoryRange
                {
                    memory = _memory,
                    offset = 0,
                    size = VK_WHOLE_SIZE
                };
                Check(Device.vkFlushMappedMemoryRanges(range), "Flush buffer memory");
            }
        }
        finally
        {
            Device.vkUnmapMemory(_memory);
        }
    }
}
