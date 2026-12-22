namespace Skald.Logging.Tests;

/// <summary>
/// Bounds waits that only expire when the tested behavior is broken.
/// </summary>
internal static class TestTimeout
{
    public static readonly TimeSpan Value = TimeSpan.FromSeconds(30);
}
