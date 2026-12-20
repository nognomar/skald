using System.Runtime.InteropServices;
using System.Text;
using SDL;

namespace Skald.Platform.Sdl;

/// <summary>
/// Owns SDL initialization and the sandbox's single window. Use and dispose on the main thread.
/// </summary>
public sealed unsafe class SdlWindow : IDisposable
{
    private SDL_Window* _window;

    public SdlWindow(string title, int width, int height)
    {
        ArgumentException.ThrowIfNullOrEmpty(title);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(width);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(height);

        if (!SDL3.SDL_Init((SDL_InitFlags)SDL3.SDL_INIT_VIDEO))
        {
            var exception = CreateException("SDL initialization");
            SDL3.SDL_Quit();
            throw exception;
        }

        try
        {
            var utf8Title = Encoding.UTF8.GetBytes(title + '\0');
            fixed (byte* titlePointer = utf8Title)
            {
                _window = SDL3.SDL_CreateWindow(
                    titlePointer,
                    width,
                    height,
                    SDL_WindowFlags.SDL_WINDOW_VULKAN |
                    SDL_WindowFlags.SDL_WINDOW_RESIZABLE |
                    SDL_WindowFlags.SDL_WINDOW_HIGH_PIXEL_DENSITY);
            }

            if (_window == null)
            {
                throw CreateException("SDL window creation");
            }
        }
        catch
        {
            SDL3.SDL_Quit();
            throw;
        }
    }

    public bool CloseRequested
    {
        get;
        private set;
    }

    public bool IsMinimized
    {
        get
        {
            ThrowIfDisposed();
            return (SDL3.SDL_GetWindowFlags(_window) & SDL_WindowFlags.SDL_WINDOW_MINIMIZED) != 0;
        }
    }

    public void Dispose()
    {
        if (_window == null)
        {
            return;
        }

        SDL3.SDL_DestroyWindow(_window);
        _window = null;
        SDL3.SDL_Quit();
    }

    public (int Width, int Height) GetSizeInPixels()
    {
        ThrowIfDisposed();

        int width;
        int height;
        if (!SDL3.SDL_GetWindowSizeInPixels(_window, &width, &height))
        {
            throw CreateException("Querying SDL window pixel size");
        }

        return (width, height);
    }

    public string[] GetVulkanInstanceExtensions()
    {
        ThrowIfDisposed();

        uint count;
        var extensions = SDL3.SDL_Vulkan_GetInstanceExtensions(&count);
        if (extensions == null)
        {
            throw CreateException("Querying Vulkan instance extensions");
        }

        var names = new string[count];
        for (var i = 0; i < names.Length; i++)
        {
            names[i] = Marshal.PtrToStringUTF8((nint)extensions[i])
                       ?? throw new InvalidOperationException("SDL returned a null Vulkan extension name.");
        }

        return names;
    }

    // The Vulkan renderer owns the returned surface and must destroy it before this window.
    public ulong CreateVulkanSurface(nint instance)
    {
        ThrowIfDisposed();

        if (IntPtr.Size != 8)
        {
            throw new PlatformNotSupportedException("The current SDL Vulkan surface bridge requires a 64-bit process.");
        }

        VkSurfaceKHR_T* surface;
        if (!SDL3.SDL_Vulkan_CreateSurface(_window, (VkInstance_T*)instance, null, &surface))
        {
            throw CreateException("Vulkan surface creation");
        }

        return (ulong)surface;
    }

    public void PollEvents()
    {
        ThrowIfDisposed();

        SDL_Event windowEvent;
        while (SDL3.SDL_PollEvent(&windowEvent))
        {
            switch ((SDL_EventType)windowEvent.type)
            {
                case SDL_EventType.SDL_EVENT_QUIT:
                case SDL_EventType.SDL_EVENT_WINDOW_CLOSE_REQUESTED:
                    CloseRequested = true;
                    break;
            }
        }
    }

    private static InvalidOperationException CreateException(string operation)
    {
        return new InvalidOperationException($"{operation} failed: {SDL3.SDL_GetError()}");
    }

    private void ThrowIfDisposed()
    {
        ObjectDisposedException.ThrowIf(_window == null, this);
    }
}
