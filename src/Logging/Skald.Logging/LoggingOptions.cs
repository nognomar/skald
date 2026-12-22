namespace Skald.Logging;

/// <summary>
/// Configuration of a <see cref="LoggingRuntime"/>, validated when the runtime is constructed. At least one
/// destination must be selected unless <see cref="MinimumLevel"/> is <see cref="LogLevel.Off"/>.
/// </summary>
public sealed class LoggingOptions
{
    /// <summary>
    /// The lowest level that is written. <see cref="LogLevel.Off"/> disables logging.
    /// </summary>
    public LogLevel MinimumLevel
    {
        get;
        init;
    } = LogLevel.Info;

    /// <summary>
    /// The maximum number of entries waiting for output. Entries submitted to a full queue are rejected.
    /// </summary>
    public int QueueCapacity
    {
        get;
        init;
    } = 4096;

    /// <summary>
    /// The maximum length of a formatted message in UTF-16 code units. Longer messages are rejected. Exception
    /// text that follows a message is truncated to fit, or omitted if there is no room for the truncation marker; the
    /// output states either. This limits queued payloads, not temporary allocations made while formatting.
    /// </summary>
    public int MaximumMessageLength
    {
        get;
        init;
    } = 8192;

    /// <summary>
    /// Whether to write UTF-8 text to the standard output stream.
    /// </summary>
    public bool WriteToConsole
    {
        get;
        init;
    }

    /// <summary>
    /// The fully qualified path of the file to append to, or null to disable file output. Missing parent
    /// directories are created.
    /// </summary>
    public string? FilePath
    {
        get;
        init;
    }

    internal void Validate()
    {
        if (!Enum.IsDefined(MinimumLevel))
        {
            throw new ArgumentOutOfRangeException(nameof(MinimumLevel), MinimumLevel, "The minimum level is not a defined log level.");
        }

        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(QueueCapacity);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(MaximumMessageLength);

        if (FilePath != null && !Path.IsPathFullyQualified(FilePath))
        {
            throw new ArgumentException("The log file path must be fully qualified.", nameof(FilePath));
        }
    }
}
