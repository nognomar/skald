using System.Numerics;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Skald.Rendering.Vulkan;
using Vortice.Vulkan;

namespace Skald.Sandbox;

/// <summary>
/// A 2D clip-space position with an RGB color, matching the inputs of vertex_color.vert.
/// </summary>
[StructLayout(LayoutKind.Sequential)]
internal readonly struct ColorVertex(Vector2 position, Vector3 color)
{
    public readonly Vector2 Position = position;
    public readonly Vector3 Color = color;

    public static VulkanVertexLayout Layout
    {
        get;
    } = new(
        [
            new VkVertexInputBindingDescription
            {
                binding = 0,
                stride = (uint)Unsafe.SizeOf<ColorVertex>(),
                inputRate = VkVertexInputRate.Vertex
            }
        ],
        [
            new VkVertexInputAttributeDescription
            {
                location = 0,
                binding = 0,
                format = VkFormat.R32G32Sfloat,
                offset = (uint)Marshal.OffsetOf<ColorVertex>(nameof(Position))
            },
            new VkVertexInputAttributeDescription
            {
                location = 1,
                binding = 0,
                format = VkFormat.R32G32B32Sfloat,
                offset = (uint)Marshal.OffsetOf<ColorVertex>(nameof(Color))
            }
        ]);
}
