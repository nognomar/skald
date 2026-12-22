namespace Skald.Logging;

/// <summary>
/// An immutable snapshot of a submitted message. <paramref name="TimestampUtc"/> is captured at submission.
/// <paramref name="IsExceptionOmitted"/> tells the consumer to state that an exception was logged with the message
/// but no part of its text fits the length limit.
/// </summary>
internal readonly record struct LogEntry(DateTime TimestampUtc, LogLevel Level, string Category, string Message, bool IsExceptionOmitted = false);
