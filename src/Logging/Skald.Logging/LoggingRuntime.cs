using System.Threading.Channels;

namespace Skald.Logging;

/// <summary>
/// Owns a bounded entry queue, the thread that writes queued entries, and the configured destinations. The
/// application composition root constructs and disposes it; instances are independent of each other.
/// </summary>
/// <remarks>
/// <para>
/// Producers never perform output I/O or wait for queue capacity. Entries are written in the order in which the
/// queue accepted them, which preserves the order of each producer's sequential calls. A destination that blocks
/// delays the other destinations and, once the queue is full, causes new entries of every level to be rejected.
/// </para>
/// <para>
/// Entries still queued when the process terminates without <see cref="Dispose"/> are lost.
/// </para>
/// </remarks>
public sealed class LoggingRuntime : IDisposable
{
    private const string NoticeCategory = "Skald.Logging";
    private const int MaximumBatchSize = 256;
    private readonly Thread _consumer;
    private readonly LogDestination[] _destinations;

    private readonly LogLevel _minimumLevel;
    private readonly Channel<LogEntry> _queue;

    // Wakes the consumer. Waiting on the channel itself would route each wake-up through the thread pool, making
    // log output and shutdown depend on pool availability. Never disposed: a producer may signal after shutdown,
    // and no wait handle is allocated.
    private readonly ManualResetEventSlim _wakeSignal = new();
    private long _acceptedCount;
    private volatile bool _isStopping;
    private long _processedCount;
    private long _rejectedFullCount;
    private long _rejectedOversizedCount;
    private long _rejectedStoppedCount;
    private long _reportedFullCount;
    private long _reportedOversizedCount;

    /// <summary>
    /// Validates the options, opens the destinations and starts the consumer thread.
    /// </summary>
    /// <exception cref="ArgumentException">An option is invalid or no destination is selected.</exception>
    /// <exception cref="IOException">The log file cannot be opened.</exception>
    /// <exception cref="UnauthorizedAccessException">Access to the log file is denied.</exception>
    public LoggingRuntime(LoggingOptions options)
        : this(options, OpenDestinations(options))
    {
    }

    /// <summary>
    /// Uses the given destinations instead of those selected by the options and takes ownership of them. Expects
    /// valid options.
    /// </summary>
    internal LoggingRuntime(LoggingOptions options, LogDestination[] destinations)
    {
        _destinations = destinations;
        try
        {
            _minimumLevel = options.MinimumLevel;
            MaximumMessageLength = options.MaximumMessageLength;
            _queue = Channel.CreateBounded<LogEntry>(new BoundedChannelOptions(options.QueueCapacity)
            {
                FullMode = BoundedChannelFullMode.Wait,
                SingleReader = true,
                SingleWriter = false,
                AllowSynchronousContinuations = false
            });
            _consumer = new Thread(Consume) { IsBackground = true, Name = "SKALD Logging" };
            _consumer.Start();
        }
        catch
        {
            CloseDestinations(destinations);
            throw;
        }
    }

    internal int MaximumMessageLength
    {
        get;
    }

    /// <summary>
    /// Stops accepting entries, writes all accepted ones, closes the destinations and waits for the consumer to
    /// finish. Can be called repeatedly. A blocked destination delays the return indefinitely. Output failures
    /// are not thrown; check <see cref="GetStatus"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Called from the consumer thread, which cannot wait for itself.</exception>
    public void Dispose()
    {
        if (Thread.CurrentThread == _consumer)
        {
            throw new InvalidOperationException("The logging runtime must be disposed by its owner, not by the logging consumer.");
        }

        // Set first, so that a write refused by the completed queue is never counted as a full queue.
        _isStopping = true;
        _queue.Writer.TryComplete();
        _wakeSignal.Set();
        _consumer.Join();
    }

    /// <summary>
    /// Creates a logger for a category. The category is part of each output line and must not be blank or contain
    /// control characters.
    /// </summary>
    public Logger CreateLogger(string category)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(category);
        if (category.Any(char.IsControl))
        {
            throw new ArgumentException("The category must not contain control characters.", nameof(category));
        }

        ObjectDisposedException.ThrowIf(_isStopping, this);
        return new Logger(this, category);
    }

    /// <summary>
    /// Returns the current totals and destination failures. Remains available after disposal.
    /// </summary>
    public LoggingStatus GetStatus()
    {
        return new LoggingStatus
        {
            AcceptedCount = Interlocked.Read(ref _acceptedCount),
            RejectedFullCount = Interlocked.Read(ref _rejectedFullCount),
            RejectedOversizedCount = Interlocked.Read(ref _rejectedOversizedCount),
            RejectedStoppedCount = Interlocked.Read(ref _rejectedStoppedCount),
            ProcessedCount = Interlocked.Read(ref _processedCount),
            Destinations = Array.ConvertAll(_destinations, destination => destination.GetStatus())
        };
    }

    internal bool IsEnabled(LogLevel level)
    {
        return level >= _minimumLevel && level < LogLevel.Off;
    }

    internal void Submit(LogLevel level, string category, string message, bool isExceptionOmitted = false)
    {
        if (message.Length > MaximumMessageLength)
        {
            Interlocked.Increment(ref _rejectedOversizedCount);
            _wakeSignal.Set();
            return;
        }

        if (_queue.Writer.TryWrite(new LogEntry(DateTime.UtcNow, level, category, message, isExceptionOmitted)))
        {
            Interlocked.Increment(ref _acceptedCount);
            _wakeSignal.Set();
        }
        else if (_isStopping)
        {
            // Also reached if shutdown began after a full queue refused the write; see LoggingStatus.
            Interlocked.Increment(ref _rejectedStoppedCount);
        }
        else
        {
            RecordFullQueueRejection();
        }
    }

    /// <summary>
    /// Counts a write refused by the full queue. The consumer may have emptied the queue and gone idle since the
    /// refusal, so it is woken to report the loss. Separate from <see cref="Submit"/> so that tests can reproduce this order.
    /// </summary>
    internal void RecordFullQueueRejection()
    {
        Interlocked.Increment(ref _rejectedFullCount);
        _wakeSignal.Set();
    }

    private static LogDestination[] OpenDestinations(LoggingOptions options)
    {
        options.Validate();
        if (options is { WriteToConsole: false, FilePath: null } && options.MinimumLevel != LogLevel.Off)
        {
            throw new ArgumentException("Select at least one log destination or set the minimum level to Off.", nameof(options));
        }

        var destinations = new List<LogDestination>();
        try
        {
            if (options.WriteToConsole)
            {
                destinations.Add(LogDestination.OpenConsole());
            }

            if (options.FilePath != null)
            {
                destinations.Add(LogDestination.OpenFile(options.FilePath));
            }

            return [.. destinations];
        }
        catch
        {
            CloseDestinations(destinations);
            throw;
        }
    }

    private static void CloseDestinations(IEnumerable<LogDestination> destinations)
    {
        foreach (var destination in destinations)
        {
            destination.Close();
        }
    }

    private void Consume()
    {
        // Every queue change and every reported kind of rejection is followed by Set, and the signal is reset before
        // the queue and the counters are examined, so a change missed by the drain leaves the signal set. Completion is
        // reported only once the queue is empty.
        do
        {
            _wakeSignal.Wait();
            _wakeSignal.Reset();
            DrainQueue();
        } while (!_queue.Reader.Completion.IsCompleted);

        // Covers entries rejected between the last drain and completion.
        ReportRejectedEntries();
        FlushDestinations();
        CloseDestinations(_destinations);
    }

    private void DrainQueue()
    {
        bool isDrained;
        do
        {
            var batchSize = 0;
            while (batchSize < MaximumBatchSize && _queue.Reader.TryRead(out var entry))
            {
                foreach (var destination in _destinations)
                {
                    destination.Write(entry);
                }

                batchSize++;
            }

            // Reporting only when the queue is empty combines losses and avoids adding output while the consumer is
            // falling behind.
            isDrained = batchSize < MaximumBatchSize;
            if (isDrained)
            {
                ReportRejectedEntries();
            }

            FlushDestinations();
            Interlocked.Add(ref _processedCount, batchSize);
        } while (!isDrained);
    }

    private void FlushDestinations()
    {
        // Writing a failure notice can expose another failure. Each destination is reported once, so this ends.
        do
        {
            foreach (var destination in _destinations)
            {
                destination.Flush();
            }
        } while (ReportFailedDestinations());
    }

    private bool ReportFailedDestinations()
    {
        var isAnyReported = false;
        foreach (var destination in _destinations)
        {
            if (destination.TryTakeUnreportedFailure(out var failure))
            {
                WriteNotice($"Output to {destination.Name} failed and was disabled: {failure.GetType()}: {failure.Message}");
                isAnyReported = true;
            }
        }

        return isAnyReported;
    }

    private void ReportRejectedEntries()
    {
        var fullCount = Interlocked.Read(ref _rejectedFullCount);
        var oversizedCount = Interlocked.Read(ref _rejectedOversizedCount);
        if (fullCount == _reportedFullCount && oversizedCount == _reportedOversizedCount)
        {
            return;
        }

        WriteNotice($"Entries rejected since the previous notice: {fullCount - _reportedFullCount} (queue full), {oversizedCount - _reportedOversizedCount} (too long).");
        _reportedFullCount = fullCount;
        _reportedOversizedCount = oversizedCount;
    }

    /// <summary>
    /// Writes directly to the healthy destinations, so that a notice neither competes for queue capacity nor causes
    /// further entries.
    /// </summary>
    private void WriteNotice(string message)
    {
        var notice = new LogEntry(DateTime.UtcNow, LogLevel.Warning, NoticeCategory, message);
        foreach (var destination in _destinations)
        {
            destination.WriteNotice(notice);
        }
    }
}
