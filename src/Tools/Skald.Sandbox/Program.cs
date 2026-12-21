using System.Diagnostics;
using Skald.Platform.Sdl;
using Skald.Rendering.Vulkan;
using Skald.Sandbox;

const string vertexTriangleScene = "vertex-triangle";
const string generatedTriangleScene = "generated-triangle";

var frameLimit = 0;
var sceneName = vertexTriangleScene;
var validArguments = args.Length % 2 == 0;
for (var i = 0; validArguments && i < args.Length; i += 2)
{
    switch (args[i])
    {
        case "--frames":
            validArguments = int.TryParse(args[i + 1], out frameLimit) && frameLimit > 0;
            break;
        case "--scene":
            sceneName = args[i + 1];
            validArguments = sceneName is vertexTriangleScene or generatedTriangleScene;
            break;
        default:
            validArguments = false;
            break;
    }
}

if (!validArguments)
{
    Console.Error.WriteLine(
        $"Usage: Skald.Sandbox [--scene {vertexTriangleScene}|{generatedTriangleScene}] [--frames positive-count]");
    return 2;
}

try
{
    using var window = new SdlWindow($"SKALD - First Triangle ({sceneName})", 1280, 720);
    using var renderer = new VulkanRenderer(window.GetVulkanInstanceExtensions(), window.CreateVulkanSurface);
    Console.WriteLine($"Scene: {sceneName}");
    using ISandboxScene triangle = sceneName == generatedTriangleScene
        ? new TriangleRenderer(renderer)
        : new VertexBufferTriangleRenderer(renderer);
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
