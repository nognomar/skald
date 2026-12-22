namespace Skald.Logging.Tests;

public sealed class LoggingRuntimeTests
{
    [Fact]
    public void RuntimesAreIndependent()
    {
        var firstStream = new TestStream();
        var secondStream = new TestStream();
        using (var second = TestLogging.CreateRuntime(secondStream, new LoggingOptions { MinimumLevel = LogLevel.Error }))
        {
            var secondLogger = second.CreateLogger("Second");
            using (var first = TestLogging.CreateRuntime(firstStream))
            {
                first.CreateLogger("First").Info("one");
                secondLogger.Info("filtered");
            }

            secondLogger.Error("two");
        }

        Assert.Equal("[INFO] First: one", TestLogging.WithoutTimestamp(Assert.Single(firstStream.Lines)));
        Assert.Equal("[ERROR] Second: two", TestLogging.WithoutTimestamp(Assert.Single(secondStream.Lines)));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    [InlineData("a\nb")]
    public void InvalidCategoryIsRejected(string category)
    {
        using var runtime = TestLogging.CreateRuntime(new TestStream());

        Assert.Throws<ArgumentException>(() => runtime.CreateLogger(category));
    }

    [Fact]
    public void InvalidOptionsAreRejected()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetPath("logs", "test.log");

        Assert.Throws<ArgumentOutOfRangeException>(() => new LoggingRuntime(new LoggingOptions { FilePath = path, MinimumLevel = (LogLevel)7 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LoggingRuntime(new LoggingOptions { FilePath = path, QueueCapacity = 0 }));
        Assert.Throws<ArgumentOutOfRangeException>(() => new LoggingRuntime(new LoggingOptions { FilePath = path, MaximumMessageLength = 0 }));
        Assert.Throws<ArgumentException>(() => new LoggingRuntime(new LoggingOptions { FilePath = "relative.log" }));
        Assert.Throws<ArgumentException>(() => new LoggingRuntime(new LoggingOptions { FilePath = "" }));
        Assert.Throws<ArgumentException>(() => new LoggingRuntime(new LoggingOptions()));

        // Options are validated before any destination is opened.
        Assert.False(Directory.Exists(directory.GetPath("logs")));
    }

    [Fact]
    public void NoDestinationIsRequiredWhenLoggingIsOff()
    {
        using var runtime = new LoggingRuntime(new LoggingOptions { MinimumLevel = LogLevel.Off });
        runtime.CreateLogger("Test").Fatal("text");

        Assert.Equal(0, runtime.GetStatus().AcceptedCount);
    }

    [Fact]
    public void FileOpenFailureIsThrownToTheOwner()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetPath("test.log");
        Directory.CreateDirectory(path);

        Assert.Throws<UnauthorizedAccessException>(() => new LoggingRuntime(new LoggingOptions { WriteToConsole = true, FilePath = path }));
    }

    [Fact]
    public async Task DisposeDrainsAcceptedEntriesAndStopsTheConsumer()
    {
        const int entryCount = 1000;
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream);
        var logger = runtime.CreateLogger("Test");
        Task shutdown;
        using (stream.BlockWrites())
        {
            for (var i = 0; i < entryCount; i++)
            {
                logger.Info($"entry {i}");
            }

            stream.WaitForWrite();
            shutdown = Task.Factory.StartNew(runtime.Dispose, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);

            // Admission closes while the destination is still blocked, and disposal cannot finish before the drain.
            Assert.True(SpinWait.SpinUntil(() =>
            {
                logger.Info("probe");
                return runtime.GetStatus().RejectedStoppedCount > 0;
            }, TestTimeout.Value));
            Assert.False(shutdown.IsCompleted);
        }

        await shutdown.WaitAsync(TestTimeout.Value, TestContext.Current.CancellationToken);

        Assert.Equal(Enumerable.Range(0, entryCount).Select(i => $"[INFO] Test: entry {i}"), stream.Lines.Select(TestLogging.WithoutTimestamp).Where(line => line.Contains("entry", StringComparison.Ordinal)));
        Assert.True(stream.IsDisposed);
        Assert.NotNull(stream.WriterThread);
        Assert.False(stream.WriterThread.IsAlive);
    }

    [Fact]
    public void ConcurrentSubmissionAndDisposalAccountForEveryEntry()
    {
        const int producerCount = 4;
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { QueueCapacity = 64 });
        var logger = runtime.CreateLogger("Test");
        var attemptCount = 0L;

        QueueTests.RunProducers(producerCount + 2, participant =>
        {
            if (participant >= producerCount)
            {
                // Two owners race to dispose while the producers are active.
                Assert.True(SpinWait.SpinUntil(() => Interlocked.Read(ref attemptCount) > 0, TestTimeout.Value));
                runtime.Dispose();
                Assert.True(stream.IsDisposed);
                return;
            }

            var attempts = 0;
            while (runtime.GetStatus().RejectedStoppedCount == 0)
            {
                logger.Info($"entry {participant} {attempts++}");
                Interlocked.Increment(ref attemptCount);
            }
        });

        var status = runtime.GetStatus();
        Assert.True(status.RejectedStoppedCount > 0);
        Assert.Equal(attemptCount, status.AcceptedCount + status.RejectedFullCount + status.RejectedStoppedCount);
        Assert.Equal(status.AcceptedCount, status.ProcessedCount);
        Assert.Equal(status.AcceptedCount, status.Destinations[0].FlushedCount);
        var entries = stream.Lines.Where(line => line.Contains("entry", StringComparison.Ordinal)).Select(TestLogging.WithoutTimestamp).ToArray();
        Assert.Equal(status.AcceptedCount, entries.Length);
        Assert.Equal(entries.Length, entries.Distinct().Count());
    }

    [Fact]
    public void DisposedRuntimeRejectsEntriesAndNewLoggers()
    {
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream);
        var logger = runtime.CreateLogger("Test");
        runtime.Dispose();
        runtime.Dispose();

        logger.Info("late");

        var status = runtime.GetStatus();
        Assert.Equal(1, status.RejectedStoppedCount);
        Assert.Equal(0, status.AcceptedCount + status.RejectedFullCount);
        Assert.Empty(stream.Lines);
        Assert.Throws<ObjectDisposedException>(() => runtime.CreateLogger("Other"));
    }

    [Fact]
    public async Task RejectionAfterTheLastDrainIsReportedAtShutdown()
    {
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { MaximumMessageLength = 1 });
        var logger = runtime.CreateLogger("Test");
        Task shutdown;
        using (stream.BlockWrites())
        {
            logger.Info("1");
            stream.WaitForWrite();

            // The consumer has already looked for losses in this drain. Shutdown completes the queue before another one.
            logger.Info("22");
            shutdown = Task.Factory.StartNew(runtime.Dispose, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            Assert.True(SpinWait.SpinUntil(() => Record.Exception(() => runtime.CreateLogger("Probe")) is ObjectDisposedException, TestTimeout.Value));
        }

        await shutdown.WaitAsync(TestTimeout.Value, TestContext.Current.CancellationToken);

        Assert.Equal(2, stream.Lines.Length);
        Assert.EndsWith("0 (queue full), 1 (too long).", stream.Lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void FailedTestReleasesBlockedOutputBeforeDisposal()
    {
        var stream = new TestStream();
        Assert.Throws<InvalidTimeZoneException>(FailWhileOutputIsBlocked);

        // A block that expires instead of being released fails the output, so the entry would be missing.
        Assert.Single(stream.Lines);
        Assert.True(stream.IsDisposed);

        void FailWhileOutputIsBlocked()
        {
            using var runtime = TestLogging.CreateRuntime(stream);
            using (stream.BlockWrites())
            {
                runtime.CreateLogger("Test").Info("message");
                stream.WaitForWrite();
                throw new InvalidTimeZoneException();
            }
        }
    }

    [Fact]
    public void ConsumerThreadCannotDisposeTheRuntime()
    {
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream);
        stream.OnWrite = runtime.Dispose;
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("message");
        }

        Assert.IsType<InvalidOperationException>(runtime.GetStatus().Destinations[0].Failure);
    }

    [Fact]
    public void CloseFailureIsRecordedInTheStatus()
    {
        var failing = new TestStream { FailOnDispose = true };
        var healthy = new TestStream();
        var runtime = TestLogging.CreateRuntime(null, failing, healthy);
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("message");
        }

        var status = runtime.GetStatus();
        Assert.IsType<IOException>(status.Destinations[0].Failure);
        Assert.Equal(1, status.Destinations[0].FlushedCount);
        Assert.True(healthy.IsDisposed);
    }
}
