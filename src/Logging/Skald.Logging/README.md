# Skald.Logging

Runtime diagnostics for the engine and games. The architectural direction is in
[ADR 0009](../../../docs/decisions/0009-runtime-file-system-and-logging.md).

## Usage

The application composition root owns one `LoggingRuntime`, passes `Logger`
instances to constructors, and disposes the runtime after everything that logs:

```csharp
using var logging = new LoggingRuntime(new LoggingOptions
{
    MinimumLevel = LogLevel.Debug,
    WriteToConsole = true,
    FilePath = logFilePath
});

var logger = logging.CreateLogger("Rendering.Vulkan");
logger.Info($"Selected GPU: {deviceName}");
```

## Contract

- **Levels.** Trace, Debug, Info, Warning, Error, Fatal; Off disables logging.
  One minimum level applies to the whole runtime and does not change.
- **Formatting.** Messages are formatted on the calling thread with the
  invariant culture, so later changes to the arguments have no effect. This can
  allocate and run user code, whose exceptions reach the caller. Interpolation
  holes of disabled messages are not evaluated; ordinary arguments are.
- **Queue.** Producers never wait for capacity or output. A full queue rejects
  new entries of every level, including Fatal. Messages above the maximum
  length are rejected rather than truncated. In addition to the queue, the
  consumer holds one entry and a small text buffer.
- **Exceptions.** Exception text follows the message on a new line. If both do
  not fit the maximum length, the exception text is cut without splitting a
  surrogate pair and ends with `... [exception text truncated]`. If not even
  this marker fits, the message is kept complete and the consumer writes
  `[exception text omitted]` below it. That line is not part of the message and
  does not count toward its maximum length.
- **Order.** Entries are written in queue acceptance order, which preserves each
  producer's order. Timestamps of concurrent producers may be out of order.
- **Loss visibility.** `GetStatus` counts accepted, rejected and processed
  entries, and flushed and undelivered entries per destination. A
  full-queue or oversized rejection wakes the consumer, which reports it once
  the queue is empty, without waiting for another entry or shutdown. Losses that
  accumulate until then share one warning; there is no minimum interval between
  warnings. Rejections counted as stopped appear only in the status, and so can
  oversized ones submitted during or after shutdown.
- **Rejections during shutdown.** If shutdown begins while the queue is full, a
  concurrent rejection can be counted as stopped instead of full. The total is
  exact: each entry is counted once.
- **Output failure.** A failed destination is not used or retried again; the
  others continue. The consumer writes one warning about each failed destination
  directly to the healthy ones, regardless of the minimum level. The warning
  is not counted as an entry. The status reports the failure even when no
  healthy destination remains. A failure to close a destination at shutdown,
  after its output was flushed, appears only in the status.
- **Shutdown.** `Dispose` stops acceptance, writes accepted entries, closes the
  destinations and joins the consumer. A blocked destination delays it without
  limit. Entries still queued at abrupt process termination are lost, and
  flushing does not protect against power loss.

## Output format

```text
2026-01-02T03:04:05.0060000Z [ERROR] Rendering.Vulkan: Device lost
    System.InvalidOperationException: ...
```

UTF-8 without a byte order mark, LF line endings on every platform. Additional
message lines are indented by four spaces. Unpaired surrogates are replaced.
Other control characters are written unchanged.

The file is opened for appending; its parent directory is created if missing.
Other processes can read it but not write to it. There is no rotation or size
limit. Console output is written as UTF-8 bytes to standard output: a console
with a different code page shows non-ASCII text incorrectly unless the
application sets `Console.OutputEncoding`. .NET ignores writes to a missing
console or closed pipe, so these are not reported as failures.

## Tests

```sh
dotnet test --project tests/Logging/Skald.Logging.Tests/Skald.Logging.Tests.csproj
```

One test writes a line to the real console; it is expected in the test output.
