using Vortice.Vulkan;
using static Skald.Rendering.Vulkan.VulkanContext;

namespace Skald.Rendering.Vulkan;

/// <summary>
/// Owns swapchain images' views and presentation semaphores.
/// The renderer must finish GPU work before replacing or disposing it.
/// </summary>
internal sealed unsafe class VulkanSwapchain : IDisposable
{
    private readonly VulkanContext _context;
    private VkExtent2D _extent;
    private VkImage[] _images = [];
    private VkSemaphore[] _renderFinished = [];
    private VkSwapchainKHR _swapchain;
    private VkImageView[] _views = [];

    public VulkanSwapchain(VulkanContext context)
    {
        _context = context;
    }

    public VkSwapchainKHR Handle => _swapchain;
    public VkExtent2D Extent => _extent;

    public VkFormat ColorFormat
    {
        get;
        private set;
    }

    private VkDeviceApi Device => _context.DeviceApi;

    public void Dispose()
    {
        DestroyResources();
    }

    public VkImage GetImage(uint index) => _images[index];
    public VkImageView GetView(uint index) => _views[index];
    public VkSemaphore GetPresentationSemaphore(uint index) => _renderFinished[index];

    public bool Recreate(int width, int height)
    {
        DestroyResources();

        Check(_context.InstanceApi.vkGetPhysicalDeviceSurfaceCapabilitiesKHR(
            _context.PhysicalDevice, _context.Surface, out var capabilities), "Query surface capabilities");

        if ((capabilities.supportedUsageFlags & VkImageUsageFlags.ColorAttachment) == 0)
        {
            throw new NotSupportedException("The surface does not support color attachments.");
        }

        _extent = capabilities.currentExtent.width != uint.MaxValue
            ? capabilities.currentExtent
            : new VkExtent2D(
                Math.Clamp((uint)width, capabilities.minImageExtent.width, capabilities.maxImageExtent.width),
                Math.Clamp((uint)height, capabilities.minImageExtent.height, capabilities.maxImageExtent.height));

        if (_extent.width == 0 || _extent.height == 0)
        {
            return false;
        }

        var format = ChooseSurfaceFormat();
        ColorFormat = format.format;
        var count = capabilities.minImageCount + 1;
        if (capabilities.maxImageCount != 0)
        {
            count = Math.Min(count, capabilities.maxImageCount);
        }

        var compositeAlpha = ChooseCompositeAlpha(capabilities.supportedCompositeAlpha);
        var info = new VkSwapchainCreateInfoKHR
        {
            surface = _context.Surface,
            minImageCount = count,
            imageFormat = format.format,
            imageColorSpace = format.colorSpace,
            imageExtent = _extent,
            imageArrayLayers = 1,
            imageUsage = VkImageUsageFlags.ColorAttachment,
            imageSharingMode = VkSharingMode.Exclusive,
            preTransform = capabilities.currentTransform,
            compositeAlpha = compositeAlpha,
            presentMode = VkPresentModeKHR.Fifo,
            clipped = true
        };
        var result = Device.vkCreateSwapchainKHR(&info, out _swapchain);
        if (result == VkResult.ErrorOutOfDateKHR)
        {
            _swapchain = default;
            return false;
        }

        Check(result, "Create swapchain");
        Check(Device.vkGetSwapchainImagesKHR(_swapchain, out count), "Query swapchain image count");
        _images = new VkImage[count];
        Check(Device.vkGetSwapchainImagesKHR(_swapchain, _images), "Get swapchain images");

        _views = new VkImageView[count];
        _renderFinished = new VkSemaphore[count];
        for (var i = 0; i < _images.Length; i++)
        {
            var viewInfo = new VkImageViewCreateInfo
            {
                image = _images[i],
                viewType = VkImageViewType.Image2D,
                format = format.format,
                subresourceRange = ColorRange()
            };
            Check(Device.vkCreateImageView(&viewInfo, out _views[i]), "Create swapchain image view");

            // A presentation semaphore is reused only after its image is acquired again.
            Check(Device.vkCreateSemaphore(out _renderFinished[i]), "Create presentation semaphore");
        }

        return true;
    }

    private VkSurfaceFormatKHR ChooseSurfaceFormat()
    {
        Check(_context.InstanceApi.vkGetPhysicalDeviceSurfaceFormatsKHR(
            _context.PhysicalDevice, _context.Surface, out var count), "Query surface format count");
        var formats = new VkSurfaceFormatKHR[count];
        Check(_context.InstanceApi.vkGetPhysicalDeviceSurfaceFormatsKHR(
            _context.PhysicalDevice, _context.Surface, formats), "Query surface formats");

        foreach (var format in formats)
        {
            if (format.format == VkFormat.B8G8R8A8Srgb && format.colorSpace == VkColorSpaceKHR.SrgbNonLinear)
            {
                return format;
            }
        }

        if (formats.Length == 0)
        {
            throw new NotSupportedException("No surface formats are available.");
        }

        foreach (var format in formats)
        {
            if (format.colorSpace == VkColorSpaceKHR.SrgbNonLinear &&
                format.format is VkFormat.R8G8B8A8Srgb or VkFormat.B8G8R8A8Unorm or VkFormat.R8G8B8A8Unorm)
            {
                return format;
            }
        }

        throw new NotSupportedException("No supported 8-bit RGBA/BGRA surface format.");
    }

    private static VkCompositeAlphaFlagsKHR ChooseCompositeAlpha(VkCompositeAlphaFlagsKHR supported)
    {
        foreach (var flag in new[]
                 {
                     VkCompositeAlphaFlagsKHR.Opaque,
                     VkCompositeAlphaFlagsKHR.PreMultiplied,
                     VkCompositeAlphaFlagsKHR.PostMultiplied,
                     VkCompositeAlphaFlagsKHR.Inherit
                 })
        {
            if ((supported & flag) != 0)
            {
                return flag;
            }
        }

        throw new NotSupportedException("No supported composite alpha mode.");
    }

    private void DestroyResources()
    {
        foreach (var semaphore in _renderFinished)
        {
            if (semaphore.IsNotNull)
            {
                Device.vkDestroySemaphore(semaphore);
            }
        }

        foreach (var view in _views)
        {
            if (view.IsNotNull)
            {
                Device.vkDestroyImageView(view);
            }
        }

        if (_swapchain.IsNotNull)
        {
            Device.vkDestroySwapchainKHR(_swapchain);
            _swapchain = default;
        }

        _renderFinished = [];
        _views = [];
        _images = [];
    }

    internal static VkImageSubresourceRange ColorRange()
    {
        return new VkImageSubresourceRange
        {
            aspectMask = VkImageAspectFlags.Color,
            levelCount = 1,
            layerCount = 1
        };
    }
}
