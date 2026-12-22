# ADR 0009: Runtime file system and logging

**Status:** Accepted

**Recorded:** 2026-12-21

**Revised:** 2026-12-23

## Context

First Triangle and First Cube step 3.1 use direct Console output for runtime
messages, including Vulkan validation callbacks. Synchronous output and
message formatting can introduce stalls on threads that should prioritize
engine work. Future logging, saved data, and content loading will also need
access to platform-specific storage.

## Decision

- Use standard .NET file APIs (`System.IO`) directly in engine and gameplay
  code. Do not introduce an engine-wide physical file system contract or
  a desktop adapter over these APIs.
- Supply log storage locations through application configuration or
  composition; keep platform-specific location policy out of the logger.
  Introduce a dedicated location service only when a concrete need arises.
  Asset access, packaging, and saved-game semantics are separate
  responsibilities, not reasons to wrap physical file I/O.
- Implement logging in a dedicated project named `Skald.Logging`. Do not
  name it Skald.Diagnostics or introduce metrics, profiling, or a broader
  diagnostics subsystem as part of this work.
- Filter disabled messages before formatting and keep output I/O off
  producer threads. Use a bounded queue and a dedicated logging consumer
  that batches output. Define overflow, failure, and shutdown behavior
  explicitly rather than allowing unbounded growth or silent loss.
- Keep logging compatible with Native AOT. Console and file output belong to
  logging consumers; file output uses standard .NET I/O.
  Native callback data must be copied while valid, and managed exceptions
  must not escape the native boundary.
- Establish a correct baseline. Defer performance benchmarking and specialized
  optimizations until profiling identifies a concrete performance problem
  involving logging. Measure the relevant costs and validate improvements
  under representative workloads. Follow [ADR 0004](0004-performance-policy.md).
  A queue implementation or unsafe optimization is not an accepted design
  merely because it is expected to be faster.
- Create one explicitly owned `LoggingRuntime` per application and inject
  concrete category `Logger` instances through constructors. Do not introduce
  a static logger, service locator or logger interface.
- As the baseline, format enabled messages into strings on the producer with
  the invariant culture, and submit them to a bounded `Channel<T>` without
  waiting. A dedicated thread writes plain UTF-8 text. Reject entries that do
  not fit the queue or whose message exceeds the length limit, with the same
  policy for every level, and count each kind of rejection. Truncate exception
  text, with an explicit marker, instead of rejecting its message. If the
  marker does not fit either, keep the whole message and record the omission in
  the entry, so that the consumer states it in the output.
- Stop using a destination after its first output failure, without retries,
  while the others continue. Expose losses and failures through a status
  snapshot. Rejections for a full queue or an oversized message also wake the
  consumer, which combines pending losses into one warning once the queue is
  empty. Do not synchronize producers with shutdown only to classify a
  rejection exactly: the total is exact, but a full-queue rejection concurrent
  with shutdown can be counted as stopped. Warn once about each output failure by writing directly to the
  healthy destinations, never through the queue. Normal shutdown drains
  accepted entries; there is no durability guarantee for crashes or power
  loss, and no bounded shutdown time.

## Rationale

Physical file access is already abstracted by .NET. A second general file
system contract would duplicate that capability without a present need.
A future platform port may require changes to the runtime, native interop,
or platform-specific storage services. This is not a commitment to a custom
.NET port or console support.
Asynchronous output isolates frequently used engine threads from output I/O,
while bounded buffering provides a predictable memory limit.

Naming logging by its specific responsibility avoids conflating it with
future diagnostics, profiling, and metric collection.

## Consequences

- The initial scope is Windows desktop runtime storage and logging, not a
  new asset system, virtual file system, production console SDK integration,
  or general-purpose diagnostics framework.
- The baseline is a correct reference for measurement, not a final performance
  design. Its default limits are functional choices, not measured budgets.
  Queue, message representation and batching can change when profiling and
  comparative measurements justify the change. Benchmark completion is not
  a requirement for the Runtime Infrastructure milestone.
- The detailed contract is documented with the
  [logging project](../../src/Logging/Skald.Logging/README.md).
- Runtime Infrastructure is scheduled before resuming First Cube step 3.2.
  Preserve the verified rendering baseline and demonstrate that its
  diagnostics still work through the logging subsystem.
- This decision extends the platform baseline in
  [ADR 0006](0006-platform-and-vulkan.md) with a concrete storage requirement;
  it does not commit SKALD to any additional target platform.
