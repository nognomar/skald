using System.Diagnostics;
using Skald.Logging;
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
    using var container = new SandboxContainer();
    var logger = container.Logger;
    var vulkanLogger = container.LoggingRuntime.CreateLogger("Rendering.Vulkan");
    try
    {
        var exitCode = RunScene(logger, vulkanLogger);
        logger.Info($"Finished with exit code {exitCode}.");
        return exitCode;
    }
    catch (Exception exception)
    {
        logger.Error(exception, "The scene failed.");
        return 1;
    }
}
catch (Exception exception)
{
    // Logging could not be initialized, for example because the log file cannot be created.
    Console.Error.WriteLine(exception);
    return 1;
}

// Releases the scene, the renderer and the window before returning, while the logger is still available.
int RunScene(Logger logger, Logger vulkanLogger)
{
    using var window = new SdlWindow($"SKALD - First Triangle ({sceneName})", 1280, 720);
    using var renderer = new VulkanRenderer(window.GetVulkanInstanceExtensions(), window.CreateVulkanSurface, vulkanLogger);
    logger.Info($"Scene started: {sceneName}");
    using ISandboxScene triangle = sceneName == generatedTriangleScene
        ? new TriangleRenderer(renderer)
        : new VertexBufferTriangleRenderer(renderer, logger);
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
            logger.Info($"Window: {size.Width}x{size.Height}, minimized: {minimized}, frame: {elapsed.TotalMilliseconds:F2} ms");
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

    logger.Info($"Presented {presentedFrames} frames in {timer.Elapsed.TotalSeconds:F2} seconds.");
    return frameLimit > 0 && presentedFrames < frameLimit ? 1 : 0;
}
