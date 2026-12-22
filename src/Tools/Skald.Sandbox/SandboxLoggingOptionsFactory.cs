using System.Globalization;
using Skald.DependencyInjection;
using Skald.Logging;

namespace Skald.Sandbox;

/// <summary>
/// Configures output to the console and to a new file per run, in the <c>logs</c> directory next to the executable.
/// Separate files let several instances run at the same time. Old files are not deleted.
/// </summary>
internal sealed class SandboxLoggingOptionsFactory : IServiceFactory<LoggingOptions>
{
    public LoggingOptions Create()
    {
        var fileName = string.Create(CultureInfo.InvariantCulture, $"sandbox-{DateTime.UtcNow:yyyyMMdd'T'HHmmss'Z'}-{Environment.ProcessId}.log");
        return new LoggingOptions
        {
            WriteToConsole = true,
            FilePath = Path.Combine(AppContext.BaseDirectory, "logs", fileName)
        };
    }
}
