using Skald.DependencyInjection;
using Skald.Logging;

namespace Skald.Sandbox;

/// <summary>
/// Composes the services of the Sandbox. It must outlive everything that logs, including the window and the renderer.
/// </summary>
[Factory<LoggingOptions, SandboxLoggingOptionsFactory>]
[Singleton<LoggingRuntime>]
[Factory<Logger, SandboxLoggerFactory>]
internal sealed partial class SandboxContainer : IApplicationContainer
{
    public partial SandboxContainer();
}
