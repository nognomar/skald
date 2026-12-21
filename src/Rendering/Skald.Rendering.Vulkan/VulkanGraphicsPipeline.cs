using Vortice.Vulkan;
using static Skald.Rendering.Vulkan.VulkanContext;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// Owns a graphics pipeline and its layout. Dispose before its renderer.
/// Do not dispose a pipeline referenced by a frame that is still being recorded.
/// The implementation supports a single color attachment, no descriptors, and either
/// shader-generated vertices or caller-described vertex buffer input.
/// </summary>
public sealed unsafe class VulkanGraphicsPipeline : IDisposable
{
    private readonly VulkanContext _context;
    private VkPipeline _pipeline;
    private VkPipelineLayout _pipelineLayout;

    internal VulkanGraphicsPipeline(VulkanContext context, VkFormat colorFormat,
        ReadOnlySpan<byte> vertexShader, ReadOnlySpan<byte> fragmentShader, VkPrimitiveTopology topology,
        VulkanVertexLayout? vertexLayout)
    {
        _context = context;
        ColorFormat = colorFormat;
        VertexLayout = vertexLayout;
        vertexLayout?.Validate(context);

        try
        {
            var layoutInfo = new VkPipelineLayoutCreateInfo();
            Check(Device.vkCreatePipelineLayout(&layoutInfo, out _pipelineLayout), "Create pipeline layout");
            CreatePipeline(vertexShader, fragmentShader, topology, vertexLayout);
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public VkFormat ColorFormat
    {
        get;
    }

    /// <summary>The vertex input layout, or null if the vertex shader generates its vertices.</summary>
    public VulkanVertexLayout? VertexLayout
    {
        get;
    }

    private VkDeviceApi Device => _context.DeviceApi;

    public void Dispose()
    {
        if (_pipeline.IsNull && _pipelineLayout.IsNull)
        {
            return;
        }

        // Resource destruction is infrequent; do not destroy a pipeline in use by the GPU.
        Device.vkDeviceWaitIdle();
        if (_pipeline.IsNotNull)
        {
            Device.vkDestroyPipeline(_pipeline);
            _pipeline = default;
        }

        if (_pipelineLayout.IsNotNull)
        {
            Device.vkDestroyPipelineLayout(_pipelineLayout);
            _pipelineLayout = default;
        }
    }

    internal VkPipeline GetHandle(VulkanContext context, VkFormat colorFormat)
    {
        ObjectDisposedException.ThrowIf(_pipeline.IsNull, this);
        if (!ReferenceEquals(_context, context) || ColorFormat != colorFormat)
        {
            throw new InvalidOperationException("The graphics pipeline is not compatible with this frame.");
        }

        return _pipeline;
    }

    private void CreatePipeline(ReadOnlySpan<byte> vertexShader, ReadOnlySpan<byte> fragmentShader, VkPrimitiveTopology topology,
        VulkanVertexLayout? vertexLayout)
    {
        var vertex = CreateShader(vertexShader, "vertex");
        VkShaderModule fragment = default;
        try
        {
            fragment = CreateShader(fragmentShader, "fragment");

            var bindings = vertexLayout != null ? vertexLayout.Bindings : default;
            var attributes = vertexLayout != null ? vertexLayout.Attributes : default;
            fixed (byte* entry = "main"u8)
            fixed (VkVertexInputBindingDescription* bindingPointer = bindings)
            fixed (VkVertexInputAttributeDescription* attributePointer = attributes)
            {
                var stages = stackalloc VkPipelineShaderStageCreateInfo[2];
                stages[0] = new VkPipelineShaderStageCreateInfo
                {
                    stage = VkShaderStageFlags.Vertex,
                    module = vertex,
                    pName = entry
                };
                stages[1] = new VkPipelineShaderStageCreateInfo
                {
                    stage = VkShaderStageFlags.Fragment,
                    module = fragment,
                    pName = entry
                };
                var vertexInput = new VkPipelineVertexInputStateCreateInfo
                {
                    vertexBindingDescriptionCount = (uint)bindings.Length,
                    pVertexBindingDescriptions = bindingPointer,
                    vertexAttributeDescriptionCount = (uint)attributes.Length,
                    pVertexAttributeDescriptions = attributePointer
                };
                var assembly = new VkPipelineInputAssemblyStateCreateInfo
                {
                    topology = topology
                };
                var viewport = new VkPipelineViewportStateCreateInfo
                {
                    viewportCount = 1,
                    scissorCount = 1
                };
                var rasterization = new VkPipelineRasterizationStateCreateInfo
                {
                    polygonMode = VkPolygonMode.Fill,
                    cullMode = VkCullModeFlags.None,
                    frontFace = VkFrontFace.CounterClockwise,
                    lineWidth = 1f
                };
                var multisampling = new VkPipelineMultisampleStateCreateInfo
                {
                    rasterizationSamples = VkSampleCountFlags.Count1
                };
                var attachment = new VkPipelineColorBlendAttachmentState
                {
                    colorWriteMask = VkColorComponentFlags.All
                };
                var colorBlend = new VkPipelineColorBlendStateCreateInfo
                {
                    attachmentCount = 1,
                    pAttachments = &attachment
                };
                var dynamicStates = stackalloc VkDynamicState[2] { VkDynamicState.Viewport, VkDynamicState.Scissor };
                var dynamicState = new VkPipelineDynamicStateCreateInfo
                {
                    dynamicStateCount = 2,
                    pDynamicStates = dynamicStates
                };
                var format = ColorFormat;
                var rendering = new VkPipelineRenderingCreateInfo
                {
                    colorAttachmentCount = 1,
                    pColorAttachmentFormats = &format
                };
                var pipelineInfo = new VkGraphicsPipelineCreateInfo
                {
                    pNext = &rendering,
                    stageCount = 2,
                    pStages = stages,
                    pVertexInputState = &vertexInput,
                    pInputAssemblyState = &assembly,
                    pViewportState = &viewport,
                    pRasterizationState = &rasterization,
                    pMultisampleState = &multisampling,
                    pColorBlendState = &colorBlend,
                    pDynamicState = &dynamicState,
                    layout = _pipelineLayout,
                    basePipelineIndex = -1
                };
                VkPipeline pipeline = default;
                var result = Device.vkCreateGraphicsPipelines(default, 1, &pipelineInfo, &pipeline);
                _pipeline = pipeline;
                Check(result, "Create graphics pipeline");
            }
        }
        finally
        {
            if (fragment.IsNotNull)
            {
                Device.vkDestroyShaderModule(fragment);
            }

            Device.vkDestroyShaderModule(vertex);
        }
    }

    private VkShaderModule CreateShader(ReadOnlySpan<byte> bytes, string stage)
    {
        if (bytes.IsEmpty || bytes.Length % sizeof(uint) != 0)
        {
            throw new ArgumentException("SPIR-V must contain a non-empty sequence of 32-bit words.", nameof(bytes));
        }

        Check(Device.vkCreateShaderModule(bytes, null, out var shader), $"Create {stage} shader");
        return shader;
    }
}
