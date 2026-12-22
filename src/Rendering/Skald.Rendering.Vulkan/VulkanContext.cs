using System.Runtime.InteropServices;
using Skald.Logging;
using Vortice.Vulkan;
using static Vortice.Vulkan.Vulkan;

namespace Skald.Rendering.Vulkan;

internal sealed unsafe class VulkanContext : IDisposable
{
    private readonly Logger _logger;

    /// <summary>
    /// Gives <see cref="DebugCallback"/> access to the logger. Vulkan can use it from the creation of the instance until
    /// its destruction, which is longer than the messenger exists.
    /// </summary>
    private GCHandle<Logger> _callbackLogger;

    private VkDebugUtilsMessengerEXT _debugMessenger;
    private VkDeviceApi? _deviceApi;
    private VkInstanceApi? _instanceApi;
    private bool _loaderInitialized;
    private VkSurfaceKHR _surface;

    public VulkanContext(string[] requiredExtensions, Func<nint, ulong> createSurface, Logger logger)
    {
        _logger = logger;
        try
        {
            Check(vkInitialize(), "Initialize Vulkan loader");
            _loaderInitialized = true;
            if (vkEnumerateInstanceVersion() < VkVersion.Version_1_3)
            {
                throw new NotSupportedException("Vulkan 1.3 is required.");
            }

            CreateInstance(requiredExtensions);
            _surface = new VkSurfaceKHR(createSurface(_instanceApi!.Instance.Handle));
            if (_surface.IsNull)
            {
                throw new InvalidOperationException("The window returned a null Vulkan surface.");
            }

            SelectPhysicalDevice();
            CreateDevice();
        }
        catch
        {
            Dispose();
            throw;
        }
    }

    public VkInstanceApi InstanceApi => _instanceApi!;
    public VkDeviceApi DeviceApi => _deviceApi ?? throw new ObjectDisposedException(nameof(VulkanContext));
    public VkSurfaceKHR Surface => _surface;

    public VkPhysicalDevice PhysicalDevice
    {
        get;
        private set;
    }

    public uint QueueFamily
    {
        get;
        private set;
    }

    public VkQueue Queue
    {
        get;
        private set;
    }

    public VkPhysicalDeviceLimits Limits
    {
        get;
        private set;
    }

    public VkPhysicalDeviceMemoryProperties MemoryProperties
    {
        get;
        private set;
    }

    public void Dispose()
    {
        if (_deviceApi != null)
        {
            _deviceApi.vkDeviceWaitIdle();
            _deviceApi.vkDestroyDevice();
            _deviceApi = null;
        }

        if (_instanceApi != null)
        {
            if (_surface.IsNotNull)
            {
                _instanceApi.vkDestroySurfaceKHR(_surface);
                _surface = default;
            }

            if (_debugMessenger.IsNotNull)
            {
                _instanceApi.vkDestroyDebugUtilsMessengerEXT(_debugMessenger);
                _debugMessenger = default;
            }

            _instanceApi.vkDestroyInstance();
            _instanceApi = null;
        }

        if (_loaderInitialized)
        {
            vkShutdown();
            _loaderInitialized = false;
        }

        // Has no effect if the handle was not allocated or is already released.
        _callbackLogger.Dispose();
    }

    internal static void Check(VkResult result, string operation)
    {
        if (result != VkResult.Success)
        {
            throw new InvalidOperationException($"{operation}: {result}");
        }
    }

    private static bool HasValidationLayer()
    {
        uint count;
        Check(vkEnumerateInstanceLayerProperties(&count, null), "Enumerate instance layer count");
        var layers = new VkLayerProperties[count];
        fixed (VkLayerProperties* layerPointer = layers)
        {
            Check(vkEnumerateInstanceLayerProperties(&count, layerPointer), "Enumerate instance layers");
            for (var i = 0; i < count; i++)
            {
                if (Marshal.PtrToStringUTF8((nint)layerPointer[i].layerName) == "VK_LAYER_KHRONOS_validation")
                {
                    return true;
                }
            }
        }

        return false;
    }

    private static bool HasDebugUtils()
    {
        uint count;
        Check(vkEnumerateInstanceExtensionProperties(null, &count, null), "Enumerate instance extension count");
        var extensions = new VkExtensionProperties[count];
        fixed (VkExtensionProperties* extensionPointer = extensions)
        {
            Check(vkEnumerateInstanceExtensionProperties(null, &count, extensionPointer), "Enumerate instance extensions");
            for (var i = 0; i < count; i++)
            {
                if (Marshal.PtrToStringUTF8((nint)extensionPointer[i].extensionName) == "VK_EXT_debug_utils")
                {
                    return true;
                }
            }
        }

        return false;
    }

    [UnmanagedCallersOnly]
    private static uint DebugCallback(
        VkDebugUtilsMessageSeverityFlagsEXT severity,
        VkDebugUtilsMessageTypeFlagsEXT type,
        VkDebugUtilsMessengerCallbackDataEXT* data,
        void* userData)
    {
        try
        {
            // Formatting copies the message, which is only valid during the callback.
            var logger = GCHandle<Logger>.FromIntPtr((nint)userData).Target;
            var message = Marshal.PtrToStringUTF8((nint)data->pMessage);
            if ((severity & VkDebugUtilsMessageSeverityFlagsEXT.Error) != 0)
            {
                logger.Error($"[{type}] {message}");
            }
            else
            {
                logger.Warning($"[{type}] {message}");
            }
        }
        catch
        {
            // Managed exceptions must not escape a native callback.
        }

        return 0;
    }

    private void CreateInstance(string[] requiredExtensions)
    {
#if DEBUG
        var validation = HasValidationLayer();
        var debugUtils = HasDebugUtils();
        if (validation)
        {
            _logger.Info("Vulkan validation: enabled");
        }
        else
        {
            _logger.Warning("Vulkan validation: unavailable");
        }
#else
        var validation = false;
        var debugUtils = false;
#endif
        var names = debugUtils
            ? requiredExtensions.Append("VK_EXT_debug_utils").Distinct().ToArray()
            : requiredExtensions.Distinct().ToArray();

        if (debugUtils)
        {
            _callbackLogger = new GCHandle<Logger>(_logger);
        }

        var pointers = new nint[names.Length];
        try
        {
            for (var i = 0; i < names.Length; i++)
            {
                pointers[i] = Marshal.StringToCoTaskMemUTF8(names[i]);
            }

            fixed (nint* extensionPointers = pointers)
            fixed (byte* appName = "SKALD"u8)
            fixed (byte* validationName = "VK_LAYER_KHRONOS_validation"u8)
            {
                var layerName = validationName;
                var application = new VkApplicationInfo
                {
                    pApplicationName = appName,
                    pEngineName = appName,
                    apiVersion = VkVersion.Version_1_3
                };
                var debugInfo = new VkDebugUtilsMessengerCreateInfoEXT
                {
                    messageSeverity = VkDebugUtilsMessageSeverityFlagsEXT.Warning | VkDebugUtilsMessageSeverityFlagsEXT.Error,
                    messageType = VkDebugUtilsMessageTypeFlagsEXT.General | VkDebugUtilsMessageTypeFlagsEXT.Validation |
                                  VkDebugUtilsMessageTypeFlagsEXT.Performance,
                    pfnUserCallback = &DebugCallback,
                    pUserData = (void*)GCHandle<Logger>.ToIntPtr(_callbackLogger)
                };
                var createInfo = new VkInstanceCreateInfo
                {
                    pApplicationInfo = &application,
                    enabledExtensionCount = (uint)names.Length,
                    ppEnabledExtensionNames = (byte**)extensionPointers,
                    enabledLayerCount = validation ? 1u : 0u,
                    ppEnabledLayerNames = validation ? &layerName : null,
                    pNext = debugUtils ? &debugInfo : null
                };

                Check(vkCreateInstance(&createInfo, out var instance), "Create Vulkan instance");
                _instanceApi = GetApi(instance);
                if (debugUtils)
                {
                    Check(_instanceApi.vkCreateDebugUtilsMessengerEXT(&debugInfo, out _debugMessenger),
                        "Create Vulkan debug messenger");
                }
            }
        }
        finally
        {
            foreach (var pointer in pointers)
            {
                Marshal.FreeCoTaskMem(pointer);
            }
        }
    }

    private void SelectPhysicalDevice()
    {
        uint count;
        Check(InstanceApi.vkEnumeratePhysicalDevices(&count, null), "Enumerate physical device count");
        var devices = new VkPhysicalDevice[count];
        fixed (VkPhysicalDevice* devicePointer = devices)
        {
            Check(InstanceApi.vkEnumeratePhysicalDevices(&count, devicePointer), "Enumerate physical devices");
        }

        foreach (var device in devices)
        {
            InstanceApi.vkGetPhysicalDeviceProperties(device, out var properties);
            if (properties.apiVersion < VkVersion.Version_1_3)
            {
                continue;
            }

            var features = new VkPhysicalDeviceVulkan13Features();
            var features2 = new VkPhysicalDeviceFeatures2 { pNext = &features };
            InstanceApi.vkGetPhysicalDeviceFeatures2(device, &features2);
            if (!features.dynamicRendering || !features.synchronization2 || !HasSwapchainExtension(device))
            {
                continue;
            }

            if (!TryFindQueue(device, out var queueFamily))
            {
                continue;
            }

            Check(InstanceApi.vkGetPhysicalDeviceSurfaceFormatsKHR(device, _surface, out var formatCount),
                "Query surface format count");
            Check(InstanceApi.vkGetPhysicalDeviceSurfacePresentModesKHR(device, _surface, out var presentModeCount),
                "Query presentation mode count");
            if (formatCount == 0 || presentModeCount == 0)
            {
                continue;
            }

            PhysicalDevice = device;
            QueueFamily = queueFamily;
            Limits = properties.limits;
            InstanceApi.vkGetPhysicalDeviceMemoryProperties(device, out var memoryProperties);
            MemoryProperties = memoryProperties;
            _logger.Info($"Vulkan device: {Marshal.PtrToStringUTF8((nint)properties.deviceName)} ({properties.apiVersion})");
            return;
        }

        throw new NotSupportedException("No Vulkan 1.3 device supports the required features and a combined graphics/present queue.");
    }

    private bool HasSwapchainExtension(VkPhysicalDevice device)
    {
        uint count;
        Check(InstanceApi.vkEnumerateDeviceExtensionProperties(device, null, &count, null),
            "Enumerate device extension count");
        var extensions = new VkExtensionProperties[count];
        fixed (VkExtensionProperties* pointer = extensions)
        {
            Check(InstanceApi.vkEnumerateDeviceExtensionProperties(device, null, &count, pointer),
                "Enumerate device extensions");
            for (var i = 0; i < count; i++)
            {
                if (Marshal.PtrToStringUTF8((nint)pointer[i].extensionName) == "VK_KHR_swapchain")
                {
                    return true;
                }
            }
        }

        return false;
    }

    private bool TryFindQueue(VkPhysicalDevice device, out uint queueFamily)
    {
        uint count;
        InstanceApi.vkGetPhysicalDeviceQueueFamilyProperties(device, &count, null);
        var families = new VkQueueFamilyProperties[count];
        fixed (VkQueueFamilyProperties* pointer = families)
        {
            InstanceApi.vkGetPhysicalDeviceQueueFamilyProperties(device, &count, pointer);
        }

        for (var i = 0u; i < count; i++)
        {
            if ((families[i].queueFlags & VkQueueFlags.Graphics) == 0 || families[i].queueCount == 0)
            {
                continue;
            }

            Check(InstanceApi.vkGetPhysicalDeviceSurfaceSupportKHR(device, i, _surface, out var supported),
                "Check queue presentation support");
            if (supported)
            {
                queueFamily = i;
                return true;
            }
        }

        queueFamily = 0;
        return false;
    }

    private void CreateDevice()
    {
        var priority = 1f;
        var queueInfo = new VkDeviceQueueCreateInfo
        {
            queueFamilyIndex = QueueFamily,
            queueCount = 1,
            pQueuePriorities = &priority
        };
        var features = new VkPhysicalDeviceVulkan13Features
        {
            dynamicRendering = true,
            synchronization2 = true
        };

        fixed (byte* extensionName = "VK_KHR_swapchain"u8)
        {
            var name = extensionName;
            var createInfo = new VkDeviceCreateInfo
            {
                pNext = &features,
                queueCreateInfoCount = 1,
                pQueueCreateInfos = &queueInfo,
                enabledExtensionCount = 1,
                ppEnabledExtensionNames = &name
            };
            Check(InstanceApi.vkCreateDevice(PhysicalDevice, &createInfo, out var device), "Create logical device");
            _deviceApi = GetApi(InstanceApi.Instance, device);
            _deviceApi.vkGetDeviceQueue(QueueFamily, 0, out var queue);
            Queue = queue;
        }
    }
}
