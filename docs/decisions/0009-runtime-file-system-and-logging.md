# ADR 0009: Runtime file system and logging

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

First Triangle and First Cube step 3.1 use direct Console output for runtime
messages, including Vulkan validation callbacks. Synchronous output and
message formatting can introduce stalls on threads that should prioritize
engine work. Future logging, saved data, and content loading will also need
access to platform-specific storage.

## Decision

- Introduce an explicit runtime file system boundary in the Platform
  subsystem. Engine and gameplay code use this boundary for physical file
  access; the initial desktop implementation uses the supported .NET file
  system APIs. Build scripts and development tools are not subject to the
  runtime contract.
- Keep platform storage locations and path policies out of engine subsystems
  and gameplay. Distinguish physical file access from asset identification,
  import, packaging, and other asset system responsibilities.
- Implement logging in a dedicated project named `Skald.Logging`. Do not
  name it Skald.Diagnostics or introduce metrics, profiling, or a broader
  diagnostics subsystem as part of this work.
- Filter disabled messages before formatting and keep output I/O off
  producer threads. Use a bounded queue and a dedicated logging consumer
  that batches output. Define overflow, failure, and shutdown behavior
  explicitly rather than allowing unbounded growth or silent loss.
- Keep logging compatible with Native AOT. Console and file output belong to
  logging consumers; file output uses the runtime file system boundary.
  Native callback data must be copied while valid, and managed exceptions
  must not escape the native boundary.
- Establish a correct baseline and measure producer overhead, allocations,
  throughput, contention, and behavior under saturation before choosing
  specialized optimizations. Follow [ADR 0004](0004-performance-policy.md).
  A queue implementation or unsafe optimization is not an accepted design
  merely because it is expected to be faster.

## Rationale

Platform storage is an existing external dependency, not a speculative game
feature. A narrow runtime boundary makes storage policy explicit without
replicating the entire System.IO API or committing to another platform.
Asynchronous output isolates frequently used engine threads from output I/O,
while bounded buffering provides a predictable memory limit.

Naming logging by its specific responsibility avoids conflating it with
future diagnostics, profiling, and metric collection.

## Consequences

- The initial scope is Windows desktop runtime storage and logging, not a
  new asset system, virtual file system, production console SDK integration,
  or general-purpose diagnostics framework.
- The exact platform project split, file system API, queue implementation,
  logger API, message representation, and overflow policy remain choices
  to resolve through the [Runtime Infrastructure milestone](../milestones/runtime-infrastructure.md).
- Runtime Infrastructure is scheduled before resuming First Cube step 3.2.
  Preserve the verified rendering baseline and demonstrate that its
  diagnostics still work through the new boundary.
- This decision extends the platform baseline in
  [ADR 0006](0006-platform-and-vulkan.md) with a concrete storage requirement;
  it does not commit SKALD to any additional target platform.
