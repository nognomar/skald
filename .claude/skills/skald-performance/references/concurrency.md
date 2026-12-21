# Concurrency and async

## Blocking, scheduling and asynchronous work

- Diagnose waiting separately from compute. Check runnable work, blocked workers, queue size, CPU utilization, lock contention, and the actual thread-affinity contract.
- Avoid sync-over-async on thread-pool workers. Wrapping blocking I/O in Task.Run merely moves the block; prefer truly asynchronous operations when available and appropriate.
- Synchronous waits may be justified on a designated worker or native synchronization boundary (e.g. a GPU fence). Never generalize a server recommendation to the render or main thread without considering frame deadlines.
- For .NET 11 runtime-async, treat opt-in features, task materialization and pooling behavior as version-specific. Verify supported SDK/compiler options and compare allocations and latency with ordinary async before enabling. Do not enable the feature globally from this advice.
- Observe background exceptions, support cancellation where relevant, and dispose registrations. Long-lived timers or work items may capture ExecutionContext and retain AsyncLocal state.
- Suppressing ExecutionContext flow or using UnsafeQueueUserWorkItem is only acceptable when the explicit context and correctness contract permits it. Capture and restore required context deliberately; do not silently remove values or security context to optimize scheduling.
- Avoid unnecessary AsyncLocal values and live state across await. Do not assume a fixed implementation threshold; profile the actual runtime. Consider explicit context parameters or immutable context data where appropriate.
- Larger thread-pool settings are an experiment, not a substitute for fixing blocking or poor scheduling. Frame-critical queues must have documented bounds, overload and shutdown behavior.

## Shared state

- Start with the simplest correct synchronization strategy (e.g. System.Threading.Lock for new lock objects where supported). Never hold locks across slow I/O or invoke unknown code inside them without a deliberate contract.
- A shared frequently updated atomic counter can create cache-line contention; measure scaling. Prefer per-partition locals and merge once when result semantics permit. Striped counters or per-worker state are candidates for approximate statistics, not a general solution for authoritative state.
- Per-core IDs are hints: threads migrate. Preserve required atomicity and validate indexing. ThreadLocal values may retain state and aggregation can allocate; bound lifetime and dispose them. A striped or thread-local sum is not necessarily a consistent snapshot.
- False sharing can arise even with different fields. Use measured cache behavior and deliberate sequential/explicit value-type layout if padding is needed. Do not assume one cache-line size on every target or that declaration order in managed classes is physical layout. Check memory overhead as well as scaling.
- Avoid unnecessary global-map Count/IsEmpty checks before an existing lookup, including ConcurrentDictionary; measure contention on the selected runtime rather than relying on internal lock implementation details.
- Do not remove volatile, barriers, atomics, or locks merely to reduce cost. Prove the publication, atomicity, ordering and lifetime contract first. Lazy-initialization and safe publication are distinct concerns. Do not copy upstream blanket advice about volatile removal or weaker fences.
- For small operations, compare range partitioning with per-element parallel delegates. Avoid parallelizing work below scheduling overhead. Use stable partitioning and reduction order where simulation determinism requires it.
