using System.Diagnostics;
using Skald.Platform.Sdl;
using Skald.Rendering.Vulkan;
using Skald.Sandbox;

var frameLimit = 0;
if (args.Length != 0 &&
    (args.Length != 2 || args[0] != "--frames" || !int.TryParse(args[1], out frameLimit) || frameLimit <= 0))
{
    Console.Error.WriteLine("Usage: Skald.Sandbox [--frames positive-count]");
    return 2;
}

try
{
    using var window = new SdlWindow("SKALD - First Triangle", 1280, 720);
    using var renderer = new VulkanRenderer(window.GetVulkanInstanceExtensions(), window.CreateVulkanSurface);
    using var triangle = new TriangleRenderer(renderer);
    var timer = Stopwatch.StartNew();
    var previousSize = (Width: 0, Height: 0);
    var wasMinimized = false;
    var previousTimestamp = Stopwatch.GetTimestamp();
    var presentedFrames = 0;

    while (!window.CloseRequested)
    {
        window.PollEvents();
        if (window.CloseRequested)
        {
            break;
        }

        var timestamp = Stopwatch.GetTimestamp();
        var elapsed = Stopwatch.GetElapsedTime(previousTimestamp, timestamp);
        previousTimestamp = timestamp;

        var size = window.GetSizeInPixels();
        var minimized = window.IsMinimized;
        if (size != previousSize || minimized != wasMinimized)
        {
            Console.WriteLine($"Window: {size.Width}x{size.Height}, minimized: {minimized}, frame: {elapsed.TotalMilliseconds:F2} ms");
            previousSize = size;
            wasMinimized = minimized;
        }

        if (minimized || size.Width <= 0 || size.Height <= 0)
        {
            triangle.Draw(0, 0);
            Thread.Sleep(16);
            continue;
        }

        if (triangle.Draw(size.Width, size.Height))
        {
            presentedFrames++;
            if (frameLimit > 0 && presentedFrames >= frameLimit)
            {
                break;
            }
        }
        else
        {
            Thread.Sleep(1);
        }
    }

    Console.WriteLine($"Presented {presentedFrames} frames in {timer.Elapsed.TotalSeconds:F2} seconds.");
    return frameLimit > 0 && presentedFrames < frameLimit ? 1 : 0;
}
catch (Exception exception)
{
    Console.Error.WriteLine(exception);
    return 1;
}
