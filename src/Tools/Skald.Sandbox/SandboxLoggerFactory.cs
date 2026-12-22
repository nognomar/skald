using Skald.DependencyInjection;
using Skald.Logging;

namespace Skald.Sandbox;

internal sealed class SandboxLoggerFactory(LoggingRuntime logging) : IServiceFactory<Logger>
{
    public Logger Create()
    {
        return logging.CreateLogger("Sandbox");
    }
}
