namespace Skald.Logging;

/// <summary>
/// Severity of a log entry, in ascending order. <see cref="Off"/> is only a minimum level setting;
/// entries cannot be written at it.
/// </summary>
public enum LogLevel
{
    Trace = 0,
    Debug = 1,
    Info = 2,
    Warning = 3,
    Error = 4,
    Fatal = 5,
    Off = 6
}
