using System.Diagnostics.CodeAnalysis;
using System.Globalization;
using System.Text;

namespace Skald.Logging;

/// <summary>
/// Writes entries as text lines to an owned stream and tracks their outcome. Only the logging consumer calls
/// the output methods; the status can be read from any thread. Output failures are recorded, never thrown.
/// </summary>
/// <remarks>
/// Encoding is UTF-8 without a byte order mark; invalid UTF-16 is replaced. Lines end with LF on every platform.
/// Each additional line of a message starts with an indent, so only entries start in the first column.
/// </remarks>
internal sealed class LogDestination
{
    private const string LineBreak = "\n";
    private const string ContinuationIndent = "    ";
    private const string ExceptionOmittedMarker = "[exception text omitted]";

    private readonly Stream _stream;
    private readonly StreamWriter _writer;
    private Exception? _failure;
    private long _flushedCount;
    private bool _isFailureReported;
    private long _undeliveredCount;
    private long _unflushedCount;

    /// <summary>
    /// Takes ownership of the stream.
    /// </summary>
    public LogDestination(string name, Stream stream)
    {
        Name = name;
        _stream = stream;
        _writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false), leaveOpen: true);
    }

    public string Name
    {
        get;
    }

    public static LogDestination OpenConsole()
    {
        return new LogDestination("Console", Console.OpenStandardOutput());
    }

    public static LogDestination OpenFile(string path)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path) ?? throw new ArgumentException("The log file path has no parent directory.", nameof(path)));

        return new LogDestination("File", new FileStream(path, FileMode.Append, FileAccess.Write, FileShare.Read, bufferSize: 0));
    }

    public LogDestinationStatus GetStatus()
    {
        return new LogDestinationStatus
        {
            Name = Name,
            FlushedCount = Volatile.Read(ref _flushedCount),
            UndeliveredCount = Volatile.Read(ref _undeliveredCount),
            Failure = Volatile.Read(ref _failure)
        };
    }

    public void Write(in LogEntry entry)
    {
        _unflushedCount++;
        WriteText(entry);
    }

    /// <summary>
    /// Writes a message of the runtime itself, which is not included in the entry counts.
    /// </summary>
    public void WriteNotice(in LogEntry notice)
    {
        WriteText(notice);
    }

    /// <summary>
    /// Flushes everything written since the previous call and updates the entry counts.
    /// </summary>
    public void Flush()
    {
        if (_failure == null)
        {
            try
            {
                _writer.Flush();
            }
            catch (Exception exception)
            {
                Volatile.Write(ref _failure, exception);
            }
        }

        ref var total = ref _failure == null ? ref _flushedCount : ref _undeliveredCount;
        Volatile.Write(ref total, total + _unflushedCount);
        _unflushedCount = 0;
    }

    /// <summary>
    /// Returns the output failure the first time it is called after the failure.
    /// </summary>
    public bool TryTakeUnreportedFailure([NotNullWhen(true)] out Exception? failure)
    {
        failure = _isFailureReported ? null : _failure;
        _isFailureReported |= failure != null;
        return failure != null;
    }

    /// <summary>
    /// Closes the stream. Does not close the writer: it is empty after a successful flush, and after a failure
    /// closing it would retry the failed output.
    /// </summary>
    public void Close()
    {
        try
        {
            _stream.Dispose();
        }
        catch (Exception exception)
        {
            Interlocked.CompareExchange(ref _failure, exception, null);
        }
    }

    private void WriteText(in LogEntry entry)
    {
        if (_failure != null)
        {
            return;
        }

        try
        {
            Span<char> timestamp = stackalloc char[32];
            entry.TimestampUtc.TryFormat(timestamp, out var timestampLength, "O", CultureInfo.InvariantCulture);
            _writer.Write(timestamp[..timestampLength]);
            _writer.Write(" [");
            _writer.Write(GetLevelName(entry.Level));
            _writer.Write("] ");
            _writer.Write(entry.Category);
            _writer.Write(": ");

            var isContinuation = false;
            foreach (var line in entry.Message.AsSpan().EnumerateLines())
            {
                if (isContinuation)
                {
                    _writer.Write(LineBreak);
                    _writer.Write(ContinuationIndent);
                }

                _writer.Write(line);
                isContinuation = true;
            }

            if (entry.IsExceptionOmitted)
            {
                _writer.Write(LineBreak);
                _writer.Write(ContinuationIndent);
                _writer.Write(ExceptionOmittedMarker);
            }

            _writer.Write(LineBreak);
        }
        catch (Exception exception)
        {
            Volatile.Write(ref _failure, exception);
        }
    }

    private static string GetLevelName(LogLevel level)
    {
        return level switch
        {
            LogLevel.Trace => "TRACE",
            LogLevel.Debug => "DEBUG",
            LogLevel.Info => "INFO",
            LogLevel.Warning => "WARNING",
            LogLevel.Error => "ERROR",
            LogLevel.Fatal => "FATAL",
            _ => throw new ArgumentOutOfRangeException(nameof(level), level, "Entries cannot have this level.")
        };
    }
}
