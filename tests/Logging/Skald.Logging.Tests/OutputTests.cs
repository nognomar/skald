using System.Globalization;
using System.Text;

namespace Skald.Logging.Tests;

public sealed class OutputTests
{
    [Fact]
    public void EntryIsWrittenInDocumentedFormat()
    {
        var stream = new TestStream();
        var destination = new LogDestination("Test", stream);

        destination.Write(new LogEntry(new DateTime(2026, 1, 2, 3, 4, 5, 6, DateTimeKind.Utc), LogLevel.Info, "Category", "Message"));
        destination.Flush();

        Assert.Equal("2026-01-02T03:04:05.0060000Z [INFO] Category: Message\n", stream.Text);
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("a\nb", "a\n    b")]
    [InlineData("a\r\nb\rc", "a\n    b\n    c")]
    [InlineData("a\n\nb\n", "a\n    \n    b\n    ")]
    [InlineData("Привет, 世界 🎮", "Привет, 世界 🎮")]
    public void MessageTextIsEncodedAndContinuationLinesAreIndented(string message, string expected)
    {
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream))
        {
            runtime.CreateLogger("Test").Info(message);
        }

        Assert.Equal($"[INFO] Test: {expected}\n", TestLogging.WithoutTimestamp(stream.Text));
    }

    [Fact]
    public void InvalidUtf16IsReplaced()
    {
        // Not a theory case: attribute metadata cannot hold an unpaired surrogate.
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream))
        {
            runtime.CreateLogger("Test").Info("unpaired \uD83C");
        }

        Assert.Equal("[INFO] Test: unpaired \uFFFD\n", TestLogging.WithoutTimestamp(stream.Text));
    }

    [Fact]
    public void TimestampIsCapturedAtSubmissionInUtc()
    {
        var stream = new TestStream();
        DateTime before;
        DateTime after;
        DateTime released;
        using (var runtime = TestLogging.CreateRuntime(stream))
        {
            var logger = runtime.CreateLogger("Test");
            using (stream.BlockWrites())
            {
                logger.Info("block the consumer");
                stream.WaitForWrite();

                before = DateTime.UtcNow;
                logger.Info("message");
                after = DateTime.UtcNow;

                // Output formatted later must still carry the submission time.
                Assert.True(SpinWait.SpinUntil(() => DateTime.UtcNow > after, TestTimeout.Value));
                released = DateTime.UtcNow;
            }
        }

        var timestamp = DateTime.Parse(stream.Lines[1].Split(' ')[0], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
        Assert.Equal(DateTimeKind.Utc, timestamp.Kind);
        Assert.InRange(timestamp, before, after);
        Assert.True(timestamp < released);
    }

    [Fact]
    public void FileOutputCreatesDirectoriesAndAppendsWithoutByteOrderMark()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetPath("nested", "logs", "test.log");
        for (var i = 0; i < 2; i++)
        {
            using var runtime = new LoggingRuntime(new LoggingOptions { FilePath = path });
            runtime.CreateLogger("Test").Info($"Запуск {i}");
        }

        var bytes = File.ReadAllBytes(path);
        Assert.NotEqual(Encoding.UTF8.Preamble.ToArray(), bytes[..3]);
        var lines = Encoding.UTF8.GetString(bytes).Split('\n');
        Assert.Equal(["[INFO] Test: Запуск 0", "[INFO] Test: Запуск 1", ""], lines.Select(TestLogging.WithoutTimestamp));
    }

    [Fact]
    public void OpenLogFileAllowsReadersButNotWriters()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetPath("test.log");
        var runtime = new LoggingRuntime(new LoggingOptions { FilePath = path });
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("message");
            Assert.True(SpinWait.SpinUntil(() => runtime.GetStatus().Destinations[0].FlushedCount == 1, TestTimeout.Value));

            // Entries are readable before shutdown because the consumer flushes when it becomes idle.
            using (var reader = new StreamReader(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)))
            {
                Assert.EndsWith("Test: message\n", reader.ReadToEnd(), StringComparison.Ordinal);
            }

            Assert.Throws<IOException>(() => new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.ReadWrite).Dispose());
            Assert.Throws<IOException>(() => new LoggingRuntime(new LoggingOptions { FilePath = path }).Dispose());
        }
    }

    [Fact]
    public void ConsoleAndFileOutputCanBeCombined()
    {
        using var directory = new TemporaryDirectory();
        var path = directory.GetPath("test.log");
        var runtime = new LoggingRuntime(new LoggingOptions { WriteToConsole = true, FilePath = path });
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("Expected console output of a logging test.");
        }

        var destinations = runtime.GetStatus().Destinations;
        Assert.Equal(["Console", "File"], destinations.Select(destination => destination.Name));
        Assert.All(destinations, destination =>
        {
            Assert.Equal(1, destination.FlushedCount);
            Assert.Null(destination.Failure);
        });
        Assert.Single(File.ReadAllLines(path));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(null)]
    public void FailedDestinationDoesNotAffectHealthyOne(int? failAfterBytes)
    {
        // Fails either by a partial write or, without a byte limit, by the flush that follows complete writes.
        var failing = new TestStream { FailAfterBytes = failAfterBytes, FailOnFlush = failAfterBytes == null };
        var healthy = new TestStream();
        var runtime = TestLogging.CreateRuntime(null, failing, healthy);
        using (runtime)
        {
            var logger = runtime.CreateLogger("Test");

            logger.Info("first");
            Assert.True(SpinWait.SpinUntil(() => runtime.GetStatus().ProcessedCount == 1, TestTimeout.Value));
            logger.Info("second");
        }

        var status = runtime.GetStatus();
        Assert.Equal(2, status.AcceptedCount);
        Assert.Equal(2, status.ProcessedCount);
        Assert.IsType<IOException>(status.Destinations[0].Failure);
        Assert.Equal(0, status.Destinations[0].FlushedCount);
        Assert.Equal(2, status.Destinations[0].UndeliveredCount);
        Assert.Null(status.Destinations[1].Failure);
        Assert.Equal(2, status.Destinations[1].FlushedCount);
        Assert.Equal(0, status.Destinations[1].UndeliveredCount);

        // No retry after the failure, one warning in the healthy destination, and both streams are closed.
        Assert.Equal(1, failing.WriteCount);
        var reason = failAfterBytes == null ? "Simulated flush failure." : "Simulated write failure.";
        Assert.Equal(["[INFO] Test: first", FailureNotice("Test0", reason), "[INFO] Test: second"], healthy.Lines.Select(TestLogging.WithoutTimestamp));
        Assert.True(failing.IsDisposed);
        Assert.True(healthy.IsDisposed);
    }

    [Fact]
    public void FailureDuringEntryWriteIsReportedAfterTheEntry()
    {
        // The message exceeds the writer's buffer, so the stream fails before the flush.
        var message = new string('x', 5000);
        var failing = new TestStream { FailAfterBytes = 0 };
        var healthy = new TestStream();
        var runtime = TestLogging.CreateRuntime(null, failing, healthy);
        using (runtime)
        {
            runtime.CreateLogger("Test").Info(message);
        }

        Assert.Equal([$"[INFO] Test: {message}", FailureNotice("Test0", "Simulated write failure.")], healthy.Lines.Select(TestLogging.WithoutTimestamp));
        Assert.Equal(1, runtime.GetStatus().Destinations[0].UndeliveredCount);
    }

    [Fact]
    public void FailureWarningDoesNotUseTheQueue()
    {
        var failing = new TestStream { FailAfterBytes = 0 };
        var healthy = new TestStream();
        var runtime = TestLogging.CreateRuntime(new LoggingOptions { QueueCapacity = 1 }, failing, healthy);
        using (runtime)
        {
            var logger = runtime.CreateLogger("Test");
            using (failing.BlockWrites())
            {
                logger.Info("held by the consumer");
                failing.WaitForWrite();
                logger.Info("queued");
                logger.Info("rejected");
            }
        }

        string[] expected =
        [
            "[INFO] Test: held by the consumer",
            FailureNotice("Test0", "Simulated write failure."),
            "[INFO] Test: queued",
            "[WARNING] Skald.Logging: Entries rejected since the previous notice: 1 (queue full), 0 (too long)."
        ];
        Assert.Equal(expected, healthy.Lines.Select(TestLogging.WithoutTimestamp));

        var status = runtime.GetStatus();
        Assert.Equal(2, status.AcceptedCount);
        Assert.Equal(2, status.ProcessedCount);
        Assert.Equal(2, status.Destinations[1].FlushedCount);
    }

    [Fact]
    public void FailureWhileReportingAnotherFailureIsReportedOnce()
    {
        var first = new TestStream { FailAfterBytes = 0 };
        var second = new TestStream();
        second.OnWrite = () =>
        {
            // The first write delivers the entry, the second one the warning about the first destination.
            if (second.WriteCount == 2)
            {
                throw new IOException("Simulated notice failure.");
            }
        };
        var healthy = new TestStream();
        var runtime = TestLogging.CreateRuntime(null, first, second, healthy);
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("message");
        }

        string[] expected =
        [
            "[INFO] Test: message",
            FailureNotice("Test0", "Simulated write failure."),
            FailureNotice("Test1", "Simulated notice failure.")
        ];
        Assert.Equal(expected, healthy.Lines.Select(TestLogging.WithoutTimestamp));

        // The entry was already flushed when the second destination failed.
        var status = runtime.GetStatus().Destinations[1];
        Assert.Equal(1, status.FlushedCount);
        Assert.Equal(0, status.UndeliveredCount);
        Assert.NotNull(status.Failure);
    }

    [Fact]
    public void StatusIsAvailableWhenEveryDestinationFailed()
    {
        var runtime = TestLogging.CreateRuntime(null, new TestStream { FailAfterBytes = 0 }, new TestStream { FailOnFlush = true });
        using (runtime)
        {
            var logger = runtime.CreateLogger("Test");
            logger.Info("first");
            Assert.True(SpinWait.SpinUntil(() => runtime.GetStatus().ProcessedCount == 1, TestTimeout.Value));
            logger.Info("second");
        }

        var status = runtime.GetStatus();
        Assert.Equal(2, status.ProcessedCount);
        Assert.All(status.Destinations, destination =>
        {
            Assert.IsType<IOException>(destination.Failure);
            Assert.Equal(0, destination.FlushedCount);
            Assert.Equal(2, destination.UndeliveredCount);
        });
    }

    private static string FailureNotice(string destination, string reason)
    {
        return $"[WARNING] Skald.Logging: Output to {destination} failed and was disabled: System.IO.IOException: {reason}";
    }
}
