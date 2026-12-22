namespace Skald.Logging;

/// <summary>
/// Output totals of one configured destination.
/// </summary>
public sealed record LogDestinationStatus
{
    public required string Name
    {
        get;
        init;
    }

    /// <summary>
    /// Entries whose write and subsequent flush succeeded. This is not a guarantee against power loss.
    /// </summary>
    public required long FlushedCount
    {
        get;
        init;
    }

    /// <summary>
    /// Entries not confirmed as written: the batch in which the destination failed, which may have been partially
    /// written, and every later entry.
    /// </summary>
    public required long UndeliveredCount
    {
        get;
        init;
    }

    /// <summary>
    /// The first output or close failure, or null. After an output failure the destination is no longer used.
    /// </summary>
    public required Exception? Failure
    {
        get;
        init;
    }
}
