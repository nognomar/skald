using Vortice.Vulkan;
using static Skald.Rendering.Vulkan.VulkanContext;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// Selects memory types from actual resource requirements and allocates dedicated device memory.
/// This is intentionally not a general-purpose allocator: each resource owns one allocation.
/// </summary>
internal static unsafe class VulkanMemory
{
    /// <summary>
    /// Returns the index of the first allowed memory type that has all required flags, preferring one
    /// that also has the preferred flags, or -1 if no allowed type satisfies the requirement.
    /// </summary>
    public static int FindMemoryType(ReadOnlySpan<VkMemoryPropertyFlags> typeFlags, uint allowedTypes,
        VkMemoryPropertyFlags required, VkMemoryPropertyFlags preferred)
    {
        var index = FindMemoryType(typeFlags, allowedTypes, required | preferred);
        return index >= 0 ? index : FindMemoryType(typeFlags, allowedTypes, required);
    }

    public static VkDeviceMemory Allocate(VulkanContext context, in VkMemoryRequirements requirements,
        VkMemoryPropertyFlags required, VkMemoryPropertyFlags preferred, out VkMemoryPropertyFlags properties)
    {
        var memoryProperties = context.MemoryProperties;
        var typeFlags = new VkMemoryPropertyFlags[memoryProperties.memoryTypeCount];
        for (var i = 0; i < typeFlags.Length; i++)
        {
            typeFlags[i] = memoryProperties.memoryTypes[i].propertyFlags;
        }

        var typeIndex = FindMemoryType(typeFlags, requirements.memoryTypeBits, required, preferred);
        if (typeIndex < 0)
        {
            throw new NotSupportedException(
                $"No memory type allowed by mask 0x{requirements.memoryTypeBits:X} has the required properties {required}.");
        }

        var allocateInfo = new VkMemoryAllocateInfo
        {
            allocationSize = requirements.size,
            memoryTypeIndex = (uint)typeIndex
        };
        Check(context.DeviceApi.vkAllocateMemory(&allocateInfo, out var memory), "Allocate device memory");
        properties = typeFlags[typeIndex];
        return memory;
    }

    private static int FindMemoryType(ReadOnlySpan<VkMemoryPropertyFlags> typeFlags, uint allowedTypes,
        VkMemoryPropertyFlags flags)
    {
        for (var i = 0; i < typeFlags.Length && i < 32; i++)
        {
            if ((allowedTypes & (1u << i)) != 0 && (typeFlags[i] & flags) == flags)
            {
                return i;
            }
        }

        return -1;
    }
}
