using System.Globalization;
using System.Text;

namespace Skald.Logging.Tests;

public sealed class LoggerTests
{
    [Fact]
    public void LevelMethodsWriteTheirLevelAndCategory()
    {
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream))
        {
            var logger = runtime.CreateLogger("Test.Category");
            var number = 1;
            logger.Trace("text");
            logger.Trace($"value {number}");
            logger.Debug("text");
            logger.Debug($"value {number}");
            logger.Info("text");
            logger.Info($"value {number}");
            logger.Warning("text");
            logger.Warning($"value {number}");
            logger.Error("text");
            logger.Error($"value {number}");
            logger.Fatal("text");
            logger.Fatal($"value {number}");
        }

        string[] levels = ["TRACE", "DEBUG", "INFO", "WARNING", "ERROR", "FATAL"];
        var expected = levels.SelectMany(level => new[] { $"[{level}] Test.Category: text", $"[{level}] Test.Category: value 1" });
        Assert.Equal(expected, stream.Lines.Select(TestLogging.WithoutTimestamp));
    }

    [Theory]
    [InlineData(LogLevel.Trace, 6)]
    [InlineData(LogLevel.Warning, 3)]
    [InlineData(LogLevel.Fatal, 1)]
    [InlineData(LogLevel.Off, 0)]
    public void MinimumLevelFiltersLowerLevels(LogLevel minimumLevel, int expectedCount)
    {
        var stream = new TestStream();
        LoggingStatus status;
        using (var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { MinimumLevel = minimumLevel }))
        {
            var logger = runtime.CreateLogger("Test");
            logger.Trace("text");
            logger.Debug("text");
            logger.Info("text");
            logger.Warning("text");
            logger.Error("text");
            logger.Fatal("text");
            status = runtime.GetStatus();

            LogLevel[] levels = [LogLevel.Trace, LogLevel.Debug, LogLevel.Info, LogLevel.Warning, LogLevel.Error, LogLevel.Fatal];
            Assert.Equal(expectedCount, levels.Count(logger.IsEnabled));
            Assert.False(logger.IsEnabled(LogLevel.Off));
        }

        Assert.Equal(expectedCount, stream.Lines.Length);

        // Disabled messages are neither accepted nor lost.
        Assert.Equal(expectedCount, status.AcceptedCount);
        Assert.Equal(0, status.RejectedFullCount + status.RejectedOversizedCount + status.RejectedStoppedCount);
    }

    [Fact]
    public void InterpolationHolesAreEvaluatedOnlyWhenEnabled()
    {
        var stream = new TestStream();
        using var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { MinimumLevel = LogLevel.Error });
        var logger = runtime.CreateLogger("Test");
        var evaluations = 0;

        logger.Trace($"{++evaluations}");
        logger.Debug($"{++evaluations}");
        logger.Info($"{++evaluations}");
        logger.Warning($"{++evaluations}");
        Assert.Equal(0, evaluations);

        logger.Error($"{++evaluations}");
        logger.Fatal($"{++evaluations}");
        Assert.Equal(2, evaluations);
    }

    [Fact]
    public void ExceptionOverloadsDoNotEvaluateHolesOrFormatWhenDisabled()
    {
        using var runtime = TestLogging.CreateRuntime(new TestStream(), new LoggingOptions { MinimumLevel = LogLevel.Off });
        var logger = runtime.CreateLogger("Test");
        var evaluations = 0;

        logger.Error(new UnformattableException(), "text");
        logger.Error(new UnformattableException(), $"{++evaluations}");
        logger.Fatal(new UnformattableException(), "text");
        logger.Fatal(new UnformattableException(), $"{++evaluations}");

        Assert.Equal(0, evaluations);
    }

    [Fact]
    public void InterpolationSupportsStandardFormattingWithInvariantCulture()
    {
        var stream = new TestStream();
        var previousCulture = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("de-DE");
        try
        {
            using var runtime = TestLogging.CreateRuntime(stream);
            var logger = runtime.CreateLogger("Test");
            ReadOnlySpan<char> span = "span";
            string? missing = null;
            logger.Info($"{1234.5} {1234.5:N1} [{42,5}] [{42,-5:X}] [{span}] [{span,6}] [{missing}] [{"text"}]");
        }
        finally
        {
            CultureInfo.CurrentCulture = previousCulture;
        }

        Assert.Equal("[INFO] Test: 1234.5 1,234.5 [   42] [2A   ] [span] [  span] [] [text]", TestLogging.WithoutTimestamp(Assert.Single(stream.Lines)));
    }

    [Fact]
    public void ExceptionFromInterpolationPropagatesAndNothingIsSubmitted()
    {
        using var runtime = TestLogging.CreateRuntime(new TestStream());
        var logger = runtime.CreateLogger("Test");

        Assert.Throws<InvalidTimeZoneException>(() => logger.Info($"value {ThrowException()}"));

        Assert.Equal(0, runtime.GetStatus().AcceptedCount);
    }

    [Fact]
    public void MutableValuesAreCapturedDuringTheCall()
    {
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream))
        {
            var logger = runtime.CreateLogger("Test");
            using (stream.BlockWrites())
            {
                logger.Info("block the consumer");
                stream.WaitForWrite();

                var value = new StringBuilder("before");
                logger.Info($"value {value}");
                value.Clear().Append("after");
            }
        }

        Assert.EndsWith("value before", stream.Lines[1], StringComparison.Ordinal);
    }

    [Fact]
    public void ExceptionTextFollowsTheMessage()
    {
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream))
        {
            var logger = runtime.CreateLogger("Test");
            var exception = new InvalidOperationException("Broken.");
            var code = 7;
            logger.Error(exception, "Failed");
            logger.Fatal(exception, $"Failed with {code}");
        }

        string[] expected =
        [
            "[ERROR] Test: Failed",
            "    System.InvalidOperationException: Broken.",
            "[FATAL] Test: Failed with 7",
            "    System.InvalidOperationException: Broken."
        ];
        Assert.Equal(expected, stream.Lines.Select(line => line.StartsWith(' ') ? line : TestLogging.WithoutTimestamp(line)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void ExceptionTextIsTruncatedOnlyWhenItDoesNotFit(int excessLength)
    {
        const string marker = "... [exception text truncated]";
        // Not a constant: constant interpolation would select the string overload instead of the handler.
        var message = "Failed";
        var exception = new FixedTextException(new string('x', 100));
        var maximumLength = message.Length + 1 + 100 - excessLength;
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream, new LoggingOptions { MaximumMessageLength = maximumLength }))
        {
            var logger = runtime.CreateLogger("Test");
            logger.Error(exception, message);
            logger.Fatal(exception, $"{message}");
            Assert.Equal(0, runtime.GetStatus().RejectedOversizedCount);
        }

        // The truncated entry uses the whole limit, including the marker.
        var expected = excessLength == 0 ? new string('x', 100) : new string('x', 99 - marker.Length) + marker;
        Assert.Equal($"[ERROR] Test: {message}", TestLogging.WithoutTimestamp(stream.Lines[0]));
        Assert.Equal($"    {expected}", stream.Lines[1]);
        Assert.Equal($"[FATAL] Test: {message}", TestLogging.WithoutTimestamp(stream.Lines[2]));
        Assert.Equal($"    {expected}", stream.Lines[3]);
        Assert.Equal(4, stream.Lines.Length);
    }

    [Theory]
    [InlineData(0, "")]
    [InlineData(1, "")]
    [InlineData(2, "🎮")]
    [InlineData(3, "🎮")]
    public void ExceptionTruncationDoesNotSplitSurrogatePairs(int roomForText, string expectedText)
    {
        const string marker = "... [exception text truncated]";
        var stream = new TestStream();
        var options = new LoggingOptions { MaximumMessageLength = "m\n".Length + roomForText + marker.Length };
        using (var runtime = TestLogging.CreateRuntime(stream, options))
        {
            runtime.CreateLogger("Test").Error(new FixedTextException(string.Concat(Enumerable.Repeat("🎮", 50))), "m");
        }

        Assert.Equal($"    {expectedText}{marker}", stream.Lines[1]);
    }

    [Theory]
    [InlineData(1, 0, 100, "[exception text omitted]")]
    [InlineData(10, 0, 100, "[exception text omitted]")]
    [InlineData(10, 1, 100, "[exception text omitted]")]
    [InlineData(10, 30, 100, "[exception text omitted]")]
    [InlineData(10, 31, 100, "... [exception text truncated]")]
    [InlineData(10, 4, 4, "[exception text omitted]")]
    [InlineData(10, 5, 4, "xxxx")]
    [InlineData(8192, 0, 100, "[exception text omitted]")]
    public void MessageIsPreservedAndLostExceptionTextIsMarked(int messageLength, int remainingLength, int exceptionLength, string expectedText)
    {
        var message = new string('m', messageLength);
        var exception = new FixedTextException(new string('x', exceptionLength));
        var options = new LoggingOptions { MaximumMessageLength = messageLength + remainingLength };
        var stream = new TestStream();
        using (var runtime = TestLogging.CreateRuntime(stream, options))
        {
            var logger = runtime.CreateLogger("Test");
            logger.Error(exception, message);
            logger.Error(exception, $"{message}");
            logger.Fatal(exception, message);
            logger.Fatal(exception, $"{message}");
            Assert.Equal(4, runtime.GetStatus().AcceptedCount);
        }

        string[] levels = ["ERROR", "ERROR", "FATAL", "FATAL"];
        var expected = levels.SelectMany(level => new[] { $"[{level}] Test: {message}", $"    {expectedText}" });
        Assert.Equal(expected, stream.Lines.Select(line => line.StartsWith(' ') ? line : TestLogging.WithoutTimestamp(line)));
    }

    [Fact]
    public void OversizedMessageWithExceptionIsRejected()
    {
        using var runtime = TestLogging.CreateRuntime(new TestStream(), new LoggingOptions { MaximumMessageLength = 100 });
        runtime.CreateLogger("Test").Error(new FixedTextException("text"), new string('x', 101));

        var status = runtime.GetStatus();
        Assert.Equal(0, status.AcceptedCount);
        Assert.Equal(1, status.RejectedOversizedCount);
    }

    private static string ThrowException()
    {
        throw new InvalidTimeZoneException();
    }

    private sealed class FixedTextException(string text) : Exception
    {
        public override string ToString()
        {
            return text;
        }
    }

    private sealed class UnformattableException : Exception
    {
        public override string ToString()
        {
            throw new InvalidOperationException("The exception must not be formatted.");
        }
    }
}
