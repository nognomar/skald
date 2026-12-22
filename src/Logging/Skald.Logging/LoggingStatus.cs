namespace Skald.Logging;

/// <summary>
/// Entry totals of a <see cref="LoggingRuntime"/> since its construction. Messages below the minimum level are
/// not counted.
/// </summary>
/// <remarks>
/// Counters are read individually, so a snapshot taken while producers or the consumer are active may be
/// internally inconsistent. Once all producers have stopped and the runtime is disposed,
/// <see cref="ProcessedCount"/> equals <see cref="AcceptedCount"/>, and for each destination
/// <see cref="LogDestinationStatus.FlushedCount"/> plus <see cref="LogDestinationStatus.UndeliveredCount"/>
/// equals <see cref="ProcessedCount"/>.
/// </remarks>
public sealed record LoggingStatus
{
    /// <summary>
    /// Entries placed in the queue. Acceptance does not imply that any destination has written the entry.
    /// </summary>
    public required long AcceptedCount
    {
        get;
        init;
    }

    /// <summary>
    /// Entries rejected because the queue was full. See <see cref="RejectedStoppedCount"/> for rejections during shutdown.
    /// </summary>
    public required long RejectedFullCount
    {
        get;
        init;
    }

    /// <summary>
    /// Entries rejected because they exceeded the maximum message length, before or after shutdown.
    /// </summary>
    public required long RejectedOversizedCount
    {
        get;
        init;
    }

    /// <summary>
    /// Entries the queue refused and whose rejection was classified once shutdown had begun. If shutdown begins while
    /// the queue is full, a concurrent rejection caused by the full queue can be counted here instead of in
    /// <see cref="RejectedFullCount"/>. Each rejection is counted exactly once, so the total is exact.
    /// </summary>
    public required long RejectedStoppedCount
    {
        get;
        init;
    }

    /// <summary>
    /// Accepted entries that the consumer has finished offering to every destination.
    /// </summary>
    public required long ProcessedCount
    {
        get;
        init;
    }

    public required IReadOnlyList<LogDestinationStatus> Destinations
    {
        get;
        init;
    }
}
