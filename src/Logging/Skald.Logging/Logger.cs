using System.Runtime.CompilerServices;

namespace Skald.Logging;

/// <summary>
/// Writes entries of one category to the <see cref="LoggingRuntime"/> that created it. Safe for concurrent use.
/// Does not own the runtime: once the runtime is disposed, entries are rejected and counted.
/// </summary>
/// <remarks>
/// Calls never wait for queue capacity or output. Messages, including exceptions, are converted to text on the
/// calling thread before the call returns, so formatting can allocate and run user code; exceptions thrown by
/// that code propagate to the caller. Interpolation holes are not evaluated when the level is disabled, but
/// ordinary arguments and already created strings are.
/// </remarks>
public sealed class Logger
{
    private const string LineBreak = "\n";
    private const string TruncationMarker = "... [exception text truncated]";

    private readonly LoggingRuntime _runtime;

    internal Logger(LoggingRuntime runtime, string category)
    {
        _runtime = runtime;
        Category = category;
    }

    public string Category
    {
        get;
    }

    public bool IsEnabled(LogLevel level)
    {
        return _runtime.IsEnabled(level);
    }

    public void Trace(string message)
    {
        Write(LogLevel.Trace, message);
    }

    public void Trace([InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Trace> message)
    {
        Write(ref message);
    }

    public void Debug(string message)
    {
        Write(LogLevel.Debug, message);
    }

    public void Debug([InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Debug> message)
    {
        Write(ref message);
    }

    public void Info(string message)
    {
        Write(LogLevel.Info, message);
    }

    public void Info([InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Info> message)
    {
        Write(ref message);
    }

    public void Warning(string message)
    {
        Write(LogLevel.Warning, message);
    }

    public void Warning([InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Warning> message)
    {
        Write(ref message);
    }

    public void Error(string message)
    {
        Write(LogLevel.Error, message);
    }

    public void Error([InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Error> message)
    {
        Write(ref message);
    }

    /// <summary>
    /// Writes the message followed by the exception text. If the combined text exceeds the maximum message length,
    /// the exception text is truncated and ends with a marker, or is omitted when the marker does not fit. An entry
    /// whose message alone exceeds the maximum is rejected.
    /// </summary>
    public void Error(Exception exception, string message)
    {
        Write(LogLevel.Error, exception, message);
    }

    /// <inheritdoc cref="Error(Exception, string)"/>
    public void Error(Exception exception, [InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Error> message)
    {
        Write(exception, ref message);
    }

    public void Fatal(string message)
    {
        Write(LogLevel.Fatal, message);
    }

    public void Fatal([InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Fatal> message)
    {
        Write(ref message);
    }

    /// <inheritdoc cref="Error(Exception, string)"/>
    public void Fatal(Exception exception, string message)
    {
        Write(LogLevel.Fatal, exception, message);
    }

    /// <inheritdoc cref="Error(Exception, string)"/>
    public void Fatal(Exception exception, [InterpolatedStringHandlerArgument("")] ref LogInterpolatedStringHandler<LogLevelConstants.Fatal> message)
    {
        Write(exception, ref message);
    }

    private void Write(LogLevel level, string message)
    {
        if (IsEnabled(level))
        {
            _runtime.Submit(level, Category, message);
        }
    }

    private void Write(LogLevel level, Exception exception, string message)
    {
        if (IsEnabled(level))
        {
            message = AppendException(message, exception, out var isExceptionOmitted);
            _runtime.Submit(level, Category, message, isExceptionOmitted);
        }
    }

    private void Write<TLevel>(ref LogInterpolatedStringHandler<TLevel> message)
        where TLevel : struct, ILogLevelConstant
    {
        if (message.IsEnabled)
        {
            _runtime.Submit(TLevel.Level, Category, message.ToStringAndClear());
        }
    }

    private void Write<TLevel>(Exception exception, ref LogInterpolatedStringHandler<TLevel> message)
        where TLevel : struct, ILogLevelConstant
    {
        if (message.IsEnabled)
        {
            var text = AppendException(message.ToStringAndClear(), exception, out var isExceptionOmitted);
            _runtime.Submit(TLevel.Level, Category, text, isExceptionOmitted);
        }
    }

    /// <summary>
    /// Adds as much of the exception text as the length limit allows. Never shortens the message itself; the runtime
    /// rejects it if it is too long on its own.
    /// </summary>
    private string AppendException(string message, Exception exception, out bool isExceptionOmitted)
    {
        isExceptionOmitted = false;
        var text = exception.ToString();
        var availableLength = _runtime.MaximumMessageLength - message.Length - LineBreak.Length;
        if (text.Length <= availableLength)
        {
            return string.Concat(message, LineBreak, text);
        }

        var keptLength = availableLength - TruncationMarker.Length;
        if (keptLength < 0)
        {
            isExceptionOmitted = true;
            return message;
        }

        if (keptLength > 0 && char.IsSurrogatePair(text[keptLength - 1], text[keptLength]))
        {
            keptLength--;
        }

        return string.Concat(message, LineBreak, text.AsSpan(0, keptLength), TruncationMarker);
    }
}
