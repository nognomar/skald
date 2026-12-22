using System.Text;

namespace Skald.Logging.Tests;

/// <summary>
/// An output stream that records its use and can hold or fail the logging consumer at a known point.
/// </summary>
internal sealed class TestStream : Stream
{
    private readonly List<byte> _content = [];
    private readonly ManualResetEventSlim _gate = new(initialState: true);
    private readonly Lock _lock = new();
    private readonly ManualResetEventSlim _writeStarted = new();
    private int _writeCount;
    private Thread? _writerThread;

    /// <summary>
    /// Runs on the writing thread before any bytes are recorded.
    /// </summary>
    public Action? OnWrite
    {
        get;
        set;
    }

    /// <summary>
    /// When set, a write records this many bytes and then fails.
    /// </summary>
    public int? FailAfterBytes
    {
        get;
        init;
    }

    public bool FailOnFlush
    {
        get;
        init;
    }

    public bool FailOnDispose
    {
        get;
        init;
    }

    public bool IsDisposed
    {
        get;
        private set;
    }

    public Thread? WriterThread => Volatile.Read(ref _writerThread);

    public int WriteCount => Volatile.Read(ref _writeCount);

    public string Text
    {
        get
        {
            lock (_lock)
            {
                return Encoding.UTF8.GetString([.. _content]);
            }
        }
    }

    /// <summary>
    /// Output lines without the terminating empty one.
    /// </summary>
    public string[] Lines => Text.Split('\n', StringSplitOptions.RemoveEmptyEntries);

    public override bool CanRead => false;

    public override bool CanSeek => false;

    public override bool CanWrite => true;

    public override long Length => throw new NotSupportedException();

    public override long Position
    {
        get => throw new NotSupportedException();
        set => throw new NotSupportedException();
    }

    /// <summary>
    /// Holds every write until the returned scope is disposed. Declare the scope inside that of the runtime, so that a
    /// failed assertion releases the consumer before the runtime waits for it.
    /// </summary>
    public IDisposable BlockWrites()
    {
        _gate.Reset();
        return new WriteBlock(_gate);
    }

    public void WaitForWrite()
    {
        Assert.True(_writeStarted.Wait(TestTimeout.Value, TestContext.Current.CancellationToken), "The consumer did not start writing.");
    }

    public override void Write(byte[] buffer, int offset, int count)
    {
        Write(buffer.AsSpan(offset, count));
    }

    public override void Write(ReadOnlySpan<byte> buffer)
    {
        Volatile.Write(ref _writerThread, Thread.CurrentThread);
        Interlocked.Increment(ref _writeCount);
        _writeStarted.Set();
        if (!_gate.Wait(TestTimeout.Value))
        {
            // Also ends a test whose own thread waits for the consumer and therefore cannot release it.
            throw new TimeoutException("The test did not release the blocked output in time.");
        }

        OnWrite?.Invoke();

        lock (_lock)
        {
            _content.AddRange(buffer[..Math.Min(buffer.Length, FailAfterBytes ?? buffer.Length)]);
        }

        if (FailAfterBytes != null)
        {
            throw new IOException("Simulated write failure.");
        }
    }

    public override void Flush()
    {
        if (FailOnFlush)
        {
            throw new IOException("Simulated flush failure.");
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        throw new NotSupportedException();
    }

    public override long Seek(long offset, SeekOrigin origin)
    {
        throw new NotSupportedException();
    }

    public override void SetLength(long value)
    {
        throw new NotSupportedException();
    }

    protected override void Dispose(bool disposing)
    {
        IsDisposed = true;
        if (FailOnDispose)
        {
            throw new IOException("Simulated close failure.");
        }
    }

    private sealed class WriteBlock(ManualResetEventSlim gate) : IDisposable
    {
        public void Dispose()
        {
            gate.Set();
        }
    }
}
