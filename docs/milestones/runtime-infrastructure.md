# Milestone: Runtime Infrastructure

**Status:** Next - implementation not started.

## Goal

Introduce the minimum runtime file system, a dedicated high-performance
logging subsystem, and compile-time application composition before resuming
First Cube step 3.2. Isolate platform
storage and potentially blocking log output from engine work without
expanding the engine into a general-purpose SDK.

The accepted direction is recorded in
[ADR 0009](../decisions/0009-runtime-file-system-and-logging.md) and
[ADR 0011](../decisions/0011-compile-time-dependency-injection.md).
[First Cube](first-cube.md) step 3.1 is the existing regression baseline.

## Implementation sequence

### 1. Runtime file system

- [ ] Define a narrow file access contract within Platform around current
  runtime needs, beginning with log storage. Establish a desktop implementation
  using .NET APIs.
- [ ] Define platform-resolved storage locations. Consider content, user
  data, logs, cache, and temporary data as distinct categories; implement
  categories and file operations needed by current consumers.
- [ ] Define ownership of returned resources, path interpretation, and
  error behavior. Test file creation, reading where supported, cleanup,
  and failure cases using isolated temporary fixtures.

**Exit:** A runtime consumer can write output without knowing a physical
platform-specific storage location.

### 2. Logging baseline

- [ ] Introduce `Skald.Logging` with explicit instance ownership and
  lifecycle. Configure levels and filter disabled messages before formatting.
- [ ] Implement bounded concurrent message ingestion, a dedicated consumer,
  batched output, and console and file output destinations. File output uses
  the runtime file system.
- [ ] Define queue saturation policy, visibility of dropped messages,
  output failures, and orderly shutdown. Specify which guarantees apply to
  normal shutdown versus abrupt process termination.
- [ ] Define message ownership and timestamps. Do not retain borrowed native
  callback memory or defer access to mutable producer-owned values.
- [ ] Verify concurrent producers, disabled logging, ordering according to
  the documented contract, saturation, errors, and draining at shutdown.

**Exit:** Producers can log without performing output I/O themselves;
buffering is bounded and delivery, loss, and shutdown behavior are tested.

### 3. Compile-time dependency injection

- [ ] Introduce the minimal `Skald.DependencyInjection` source-generated
  composition workflow: singleton registrations, constructor injection,
  strongly typed construction, and explicit ownership.
- [ ] Diagnose missing or ambiguous dependencies, cycles, and invalid
  constructor selection at compile time. Test valid and invalid graphs.
- [ ] Verify singleton identity, dependency-safe disposal order, and
  cleanup of partially constructed graphs. Keep engine lifecycle
  orchestration separate from DI.
- [ ] Design registration so that application options can select from
  statically known alternatives without runtime reflection; implement
  selection features when required by the current composition.
- [ ] Compose the runtime file system and logger through the generated
  container at application startup. Do not resolve dependencies from
  frame or entity processing paths.
- [ ] Verify the generated code builds under the repository's warning
  policy. Exercise an available Native AOT publish target or report the
  specific verification limitation.

**Exit:** The application composes the file system and logger with generated
construction code; invalid static graphs are rejected and resource lifetime
behavior is verified. No runtime reflection-based construction.

### 4. Performance evidence

- [ ] Establish reproducible benchmark workloads and the baseline before
  proposing performance-oriented unsafe code or a specialized queue.
- [ ] Measure disabled logging overhead, enabled producer latency (including
  tail latency under contention), allocations, consumer throughput, and
  saturation behavior. Record workload, environment, and results.
- [ ] Compare candidate optimizations against the baseline with correctness
  checks and representative workloads. Consider standard .NET primitives
  such as Channel<T> first; do not assume a final queue technology.
- [ ] Select the implementation using measured benefits and maintenance
  trade-offs. Record known limitations and avoid arbitrary performance claims.

**Exit:** Measured performance and correctness evidence justify the chosen
implementation. No unsupported zero-allocation or latency guarantees.

### 5. Integration and regression

- [ ] Replace existing runtime diagnostic Console calls in the Vulkan
  backend and Sandbox with the logging API. Direct command-line usage output
  may remain console output when it is not a runtime diagnostic.
- [ ] Initialize logging and platform storage at application composition;
  use the generated DI composition and dispose them in an order that preserves
  diagnostics during engine shutdown.
- [ ] Copy native Vulkan callback message data before returning and preserve
  the managed-exception boundary.
- [ ] Run the generated-triangle and vertex-triangle smoke and lifecycle
  checks, including Debug validation and clean shutdown. Confirm diagnostics
  reach the configured destination.

**Exit:** Both verified triangle scenarios still work and runtime diagnostic
messages use the new logging subsystem.

## Acceptance criteria

| Check             | Expected result                                                                                                                        |
|-------------------|----------------------------------------------------------------------------------------------------------------------------------------|
| Build             | Debug and Release pass with repository-wide warning and style enforcement.                                                             |
| Storage           | Runtime log file access uses the Platform boundary; current storage operations and failure cases are tested.                           |
| Composition       | Generated DI connects runtime storage and logging; invalid graphs, singleton identity, disposal and failure cleanup are tested.        |
| Producer behavior | No output I/O on producer threads; disabled messages avoid unnecessary formatting; behavior under a full queue is explicit and tested. |
| Resource lifetime | Logging and file resources have explicit ownership; normal shutdown drains according to the documented contract.                       |
| Performance       | Reproducible measurements establish producer overhead, allocations, contention, and throughput; optimizations are evidence-driven.     |
| Regression        | Both existing Sandbox triangle scenes remain working, with Vulkan diagnostics and window lifecycle verified.                           |
| Deployment        | No unapproved dependencies; preserve Native AOT compatibility and report any unverified publish paths.                                 |

## Open implementation choices

- Concrete platform project boundaries, storage location API, path model,
  and supported file operations.
- Logging API and message representation, logger configuration, levels,
  timestamp policy, and ordering guarantees across concurrent producers.
- Queue capacity, overflow policy for different severity levels, consumer
  wake-up and batching strategy, and output failure behavior.
- DI registration syntax, generator/runtime project boundaries, and any
  compiler tooling references; defer additional lifetimes and configuration
  features until actual consumers require them.
- Benchmark and test harness. Discuss any new framework or dependency with
  the owner before adding it. A benchmark skill may be introduced once the
  repeatable workflow is established.
- Quantitative performance targets based on representative engine workloads.

## Non-goals

No asset pipeline, virtual or packed file system, mount system, console port,
metrics or profiling subsystem, log analytics, distributed logging, or
custom unsafe queue without comparative evidence. No general-purpose DI
container feature parity or runtime discovery. Do not start First Cube
step 3.2 until this milestone is complete.

## Implementation evidence

None yet. Record actual results and limitations as the implementation proceeds.
