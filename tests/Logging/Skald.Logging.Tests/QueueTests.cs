using System.Globalization;
using System.Text.RegularExpressions;

namespace Skald.Logging.Tests;

public sealed class QueueTests
{
    [Fact]
    public void ConcurrentProducersDeliverEveryEntryOnceInProducerOrder()
    {
        const int producerCount = 8;
        const int entriesPerProducer = 2000;
        var stream = new TestStream();
        var options = new LoggingOptions { QueueCapacity = producerCount * entriesPerProducer };
        var runtime = TestLogging.CreateRuntime(stream, options);
        using (runtime)
        {
            var logger = runtime.CreateLogger("Test");

            RunProducers(producerCount, producer =>
            {
                for (var i = 0; i < entriesPerProducer; i++)
                {
                    logger.Info($"{producer} {i}");
                }
            });
        }

        var status = runtime.GetStatus();
        Assert.Equal(producerCount * entriesPerProducer, status.AcceptedCount);
        Assert.Equal(status.AcceptedCount, status.ProcessedCount);
        Assert.Equal(status.AcceptedCount, status.Destinations[0].FlushedCount);

        var sequences = stream.Lines
            .Select(line => line[(line.LastIndexOf(':') + 2)..].Split(' '))
            .ToLookup(parts => int.Parse(parts[0], CultureInfo.InvariantCulture), parts => int.Parse(parts[1], CultureInfo.InvariantCulture));
        Assert.Equal(producerCount, sequences.Count);
        Assert.All(sequences, sequence => Assert.Equal(Enumerable.Range(0, entriesPerProducer), sequence));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(4)]
    public void FullQueueRejectsNewEntriesOfEveryLevelWithoutBlocking(int capacity)
    {
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { QueueCapacity = capacity });
        using (runtime)
        {
            var logger = runtime.CreateLogger("Test");
            using (stream.BlockWrites())
            {
                logger.Info("held by the consumer");
                stream.WaitForWrite();

                // The consumer is blocked in output, so returning from these calls proves that producers do not wait for it.
                for (var i = 0; i < capacity; i++)
                {
                    logger.Info($"queued {i}");
                }

                logger.Info("rejected");
                logger.Fatal("rejected");

                var overloaded = runtime.GetStatus();
                Assert.Equal(capacity + 1, overloaded.AcceptedCount);
                Assert.Equal(2, overloaded.RejectedFullCount);
                Assert.Equal(0, overloaded.ProcessedCount);
                Assert.Equal(0, overloaded.RejectedOversizedCount + overloaded.RejectedStoppedCount);
            }
        }

        string[] expected =
        [
            "[INFO] Test: held by the consumer",
            .. Enumerable.Range(0, capacity).Select(i => $"[INFO] Test: queued {i}"),
            "[WARNING] Skald.Logging: Entries rejected since the previous notice: 2 (queue full), 0 (too long)."
        ];
        Assert.Equal(expected, stream.Lines.Select(TestLogging.WithoutTimestamp));

        var status = runtime.GetStatus();
        Assert.Equal(capacity + 1, status.AcceptedCount);
        Assert.Equal(capacity + 1, status.ProcessedCount);
        Assert.Equal(capacity + 1, status.Destinations[0].FlushedCount);
        Assert.Equal(2, status.RejectedFullCount);
    }

    [Fact]
    public void OversizedEntriesAreRejectedAndReported()
    {
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { MaximumMessageLength = 5 });
        using (runtime)
        {
            var logger = runtime.CreateLogger("Test");
            var number = 123456;
            logger.Info("12345");
            logger.Info("123456");
            logger.Info($"{number}");
        }

        var status = runtime.GetStatus();
        Assert.Equal(1, status.AcceptedCount);
        Assert.Equal(2, status.RejectedOversizedCount);
        Assert.Equal(0, status.RejectedFullCount);
        Assert.Single(stream.Lines, line => line.EndsWith("Test: 12345", StringComparison.Ordinal));

        // Notices may be split, depending on when the consumer became idle, but must add up to the exact loss.
        Assert.Equal(2, GetReportedCount(stream, "too long"));
        Assert.Equal(0, GetReportedCount(stream, "queue full"));
    }

    [Fact]
    public void OversizedEntriesAreReportedWithoutFurtherEntriesOrDisposal()
    {
        var stream = new TestStream();
        using var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { MaximumMessageLength = 5 });
        var logger = runtime.CreateLogger("Test");
        using (stream.BlockWrites())
        {
            logger.Info("123456");
            stream.WaitForWrite();

            // The consumer has already read the counters for the first notice, so these need another one, but only one.
            logger.Info("123456");
            logger.Info("123456");
            logger.Info("123456");
        }

        Assert.True(SpinWait.SpinUntil(() => stream.Lines.Length == 2, TestTimeout.Value));
        string[] expected =
        [
            "[WARNING] Skald.Logging: Entries rejected since the previous notice: 0 (queue full), 1 (too long).",
            "[WARNING] Skald.Logging: Entries rejected since the previous notice: 0 (queue full), 3 (too long)."
        ];
        Assert.Equal(expected, stream.Lines.Select(TestLogging.WithoutTimestamp));
        Assert.Equal(0, runtime.GetStatus().AcceptedCount);
    }

    [Fact]
    public void FullQueueRejectionCountedAfterTheLastDrainIsReportedWithoutFurtherEntriesOrDisposal()
    {
        var stream = new TestStream();
        var runtime = TestLogging.CreateRuntime(stream);
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("message");
            Assert.True(SpinWait.SpinUntil(() => runtime.GetStatus().ProcessedCount == 1, TestTimeout.Value));

            // Stands for a producer that was suspended between the refused write and counting it, which cannot be forced
            // through the public API.
            runtime.RecordFullQueueRejection();

            Assert.True(SpinWait.SpinUntil(() => GetReportedCount(stream, "queue full") == 1, TestTimeout.Value));
            Assert.Equal(2, stream.Lines.Length);
            Assert.Equal(1, runtime.GetStatus().RejectedFullCount);
        }
    }

    [Fact]
    public void OutputRunsOnlyOnTheConsumerThread()
    {
        bool? isThreadPoolThread = null;
        var stream = new TestStream { OnWrite = () => isThreadPoolThread = Thread.CurrentThread.IsThreadPoolThread };
        var runtime = TestLogging.CreateRuntime(stream);
        using (runtime)
        {
            runtime.CreateLogger("Test").Info("message");
        }

        Assert.NotNull(stream.WriterThread);
        Assert.NotEqual(Thread.CurrentThread, stream.WriterThread);
        Assert.False(isThreadPoolThread);
    }

    /// <summary>
    /// Adds up the losses of one kind over all notices, each of which contains "{count} ({kind})".
    /// </summary>
    private static long GetReportedCount(TestStream stream, string kind)
    {
        return Regex.Matches(stream.Text, $@"(\d+) \({kind}\)").Sum(match => long.Parse(match.Groups[1].Value, CultureInfo.InvariantCulture));
    }

    internal static void RunProducers(int count, Action<int> produce)
    {
        var barrier = new Barrier(count);
        using (barrier)
        {
            var tasks = Enumerable.Range(0, count).Select(producer => Task.Factory.StartNew(() =>
            {
                barrier.SignalAndWait();
                produce(producer);
            }, TestContext.Current.CancellationToken, TaskCreationOptions.LongRunning, TaskScheduler.Default)).ToArray();
            Assert.True(Task.WaitAll(tasks, (int)TestTimeout.Value.TotalMilliseconds, TestContext.Current.CancellationToken), "The producers did not finish.");
        }
    }
}
