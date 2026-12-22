namespace Skald.Logging.Tests;

internal static class TestLogging
{
    public static LoggingRuntime CreateRuntime(TestStream stream, LoggingOptions? options = null)
    {
        return CreateRuntime(options, stream);
    }

    public static LoggingRuntime CreateRuntime(LoggingOptions? options, params TestStream[] streams)
    {
        var destinations = streams.Select((stream, index) => new LogDestination($"Test{index}", stream)).ToArray();
        return new LoggingRuntime(options ?? new LoggingOptions { MinimumLevel = LogLevel.Trace }, destinations);
    }

    /// <summary>
    /// Returns the part of an output line that follows the timestamp.
    /// </summary>
    public static string WithoutTimestamp(string line)
    {
        return line[(line.IndexOf(' ', StringComparison.Ordinal) + 1)..];
    }
}
