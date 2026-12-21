using Vortice.Vulkan;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// Describes the vertex buffer bindings and shader input attributes consumed by a graphics pipeline.
/// The consumer defines the vertex types and their layout.
/// </summary>
public sealed class VulkanVertexLayout
{
    private readonly VkVertexInputAttributeDescription[] _attributes;
    private readonly VkVertexInputBindingDescription[] _bindings;

    public VulkanVertexLayout(ReadOnlySpan<VkVertexInputBindingDescription> bindings,
        ReadOnlySpan<VkVertexInputAttributeDescription> attributes)
    {
        if (bindings.IsEmpty)
        {
            throw new ArgumentException("A vertex layout requires at least one binding.", nameof(bindings));
        }

        if (attributes.IsEmpty)
        {
            throw new ArgumentException("A vertex layout requires at least one attribute.", nameof(attributes));
        }

        _bindings = bindings.ToArray();
        _attributes = attributes.ToArray();

        var bindingNumbers = new HashSet<uint>();
        foreach (var binding in _bindings)
        {
            if (!bindingNumbers.Add(binding.binding))
            {
                throw new ArgumentException($"Vertex binding {binding.binding} is declared more than once.", nameof(bindings));
            }

            if (binding.stride == 0)
            {
                throw new ArgumentException($"Vertex binding {binding.binding} has a zero stride.", nameof(bindings));
            }

            if (binding.inputRate is not (VkVertexInputRate.Vertex or VkVertexInputRate.Instance))
            {
                throw new ArgumentException($"Vertex binding {binding.binding} has an invalid input rate.", nameof(bindings));
            }
        }

        var locations = new HashSet<uint>();
        foreach (var attribute in _attributes)
        {
            if (!locations.Add(attribute.location))
            {
                throw new ArgumentException($"Vertex attribute location {attribute.location} is declared more than once.",
                    nameof(attributes));
            }

            if (!bindingNumbers.Contains(attribute.binding))
            {
                throw new ArgumentException(
                    $"Vertex attribute location {attribute.location} refers to undeclared binding {attribute.binding}.",
                    nameof(attributes));
            }

            if (attribute.format == VkFormat.Undefined)
            {
                throw new ArgumentException($"Vertex attribute location {attribute.location} has an undefined format.",
                    nameof(attributes));
            }
        }
    }

    public ReadOnlySpan<VkVertexInputBindingDescription> Bindings => _bindings;
    public ReadOnlySpan<VkVertexInputAttributeDescription> Attributes => _attributes;

    /// <summary>Checks the layout against the actual device limits and vertex format support.</summary>
    internal void Validate(VulkanContext context)
    {
        var limits = context.Limits;
        if (_bindings.Length > limits.maxVertexInputBindings || _attributes.Length > limits.maxVertexInputAttributes)
        {
            throw new NotSupportedException("The vertex layout exceeds the device's vertex input limits.");
        }

        foreach (var binding in _bindings)
        {
            if (binding.binding >= limits.maxVertexInputBindings || binding.stride > limits.maxVertexInputBindingStride)
            {
                throw new NotSupportedException($"Vertex binding {binding.binding} exceeds the device's vertex input limits.");
            }
        }

        foreach (var attribute in _attributes)
        {
            if (attribute.location >= limits.maxVertexInputAttributes || attribute.offset > limits.maxVertexInputAttributeOffset)
            {
                throw new NotSupportedException(
                    $"Vertex attribute location {attribute.location} exceeds the device's vertex input limits.");
            }

            context.InstanceApi.vkGetPhysicalDeviceFormatProperties(context.PhysicalDevice, attribute.format, out var properties);
            if ((properties.bufferFeatures & VkFormatFeatureFlags.VertexBuffer) == 0)
            {
                throw new NotSupportedException($"Vertex attribute format {attribute.format} is not supported by the device.");
            }
        }
    }
}
