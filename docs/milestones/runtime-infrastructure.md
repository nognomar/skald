# Milestone: Runtime Infrastructure

**Status:** Complete on Windows; independently reviewed on 2026-12-23.

## Goal

Introduce a dedicated logging subsystem using standard
.NET I/O and compile-time application composition before resuming First
Cube step 3.2. Keep platform-specific log location policy at application
composition and potentially blocking log output off engine producer threads.

The accepted direction is recorded in
[ADR 0009](../decisions/0009-runtime-file-system-and-logging.md) and
[ADR 0011](../decisions/0011-compile-time-dependency-injection.md).
[First Cube](first-cube.md) step 3.1 is the existing regression baseline.

## Implementation sequence

### 1. Logging research and design

- [x] Review the ZLogger source from the owner-provided checkout under
  `.local/`. Record the exact revision and inspect its license and any
  relevant third-party notices before considering code reuse.
- [x] Trace the enabled and disabled logging paths: API design, level
  filtering, message representation, formatting, allocations, ownership,
  and compile-time generation.
- [x] Analyze concurrency and delivery: producer synchronization, queue
  implementation and capacity, saturation behavior, consumer scheduling,
  batching, file and console I/O, error handling, and shutdown.
- [x] Distinguish Unity-specific and Microsoft.Extensions.Logging integration
  requirements from techniques applicable to standalone .NET and Native AOT.
- [x] Review existing tests and benchmarks, including what their workloads
  actually measure. Separate source-backed observations, upstream benchmark
  results, and unverified performance hypotheses.
- [x] Record findings in `.local/reports/` with source file references,
  trade-offs, and a recommendation for each relevant technique. Define
  the proposed SKALD API, concurrency model, delivery guarantees, and
  baseline verification plan; agree on the test framework and project
  setup with the owner before implementation.

**Exit:** The owner has reviewed the research and approved a concrete
logging design and test setup. ZLogger is a technical reference, not an
approved dependency or a mandate to reproduce its implementation. Any
performance-oriented adoption still requires representative SKALD
correctness checks and comparative measurements.

### 2. Logging baseline

- [x] Introduce `Skald.Logging` with explicit instance ownership and
  lifecycle. Configure levels and filter disabled messages before formatting.
- [x] Implement bounded concurrent message ingestion, a dedicated consumer,
  batched output, and console and file output destinations using standard
  .NET APIs.
- [x] Configure the log storage location at application composition; define
  file creation, resource ownership, path handling, and I/O failure behavior.
  Verify these behaviors with isolated fixtures once a test setup is agreed.
- [x] Define queue saturation policy, visibility of dropped messages,
  output failures, and orderly shutdown. Specify which guarantees apply to
  normal shutdown versus abrupt process termination.
- [x] Define message ownership and timestamps. Do not retain borrowed native
  callback memory or defer access to mutable producer-owned values.
- [x] Verify concurrent producers, disabled logging, ordering according to
  the documented contract, saturation, errors, and draining at shutdown.

**Exit:** Producers can log without performing output I/O themselves;
buffering is bounded and delivery, loss, and shutdown behavior are tested.

### 3. Compile-time dependency injection

- [x] Introduce the minimal `Skald.DependencyInjection` source-generated
  composition workflow: singleton registrations, constructor injection,
  factories, aliases, strongly typed construction, and explicit ownership.
- [x] Generate modules in their declaring assemblies. Import only public
  registered services; verify that internal implementations remain internal
  across assembly boundaries. Preserve singleton identity through aliases.
- [x] Support a concrete parent container instance supplied via the child
  constructor. Verify shared parent services, independent child lifetimes,
  and compile-time diagnostics for conflicting visible registrations.
- [x] Diagnose missing or ambiguous dependencies, cycles, and invalid
  constructor selection at compile time. Test valid and invalid graphs.
- [x] Verify singleton identity, dependency-safe disposal order, and
  cleanup of partially constructed graphs. Keep engine lifecycle
  orchestration separate from DI.
- [x] Compose the logger and its configuration through the generated
  container at application startup. Do not resolve dependencies from
  frame or entity processing paths.
- [x] Verify the generated code builds under the repository's warning
  policy. Exercise an available Native AOT publish target or report the
  specific verification limitation.

**Exit:** The application composes logging and its configuration with generated
construction code; invalid static graphs are rejected, module visibility and
parent-child composition preserve ownership, and resource lifetime behavior
is verified. No runtime reflection-based construction.

### 4. Integration and regression

- [x] Replace existing runtime diagnostic Console calls in the Vulkan
  backend and Sandbox with the logging API. Direct command-line usage output
  may remain console output when it is not a runtime diagnostic.
- [x] Initialize logging with its configured storage location at application
  composition; use the generated DI composition and preserve diagnostics
  until engine shutdown is complete.
- [x] Copy native Vulkan callback message data before returning and preserve
  the managed-exception boundary.
- [x] Make Native AOT publication explicit via `PublishAot`, preserving
  ordinary JIT development builds; verify both paths after diagnostic migration.
- [x] Run the generated-triangle and vertex-triangle smoke and lifecycle
  checks, including Debug validation and clean shutdown. Confirm diagnostics
  reach the configured destination.

**Exit:** Both verified triangle scenarios still work and runtime diagnostic
messages use the new logging subsystem.

## Acceptance criteria

| Check             | Expected result                                                                                                                        |
|-------------------|----------------------------------------------------------------------------------------------------------------------------------------|
| Build             | Debug and Release pass with repository-wide warning and style enforcement.                                                             |
| Storage           | Log file access uses standard .NET I/O at the configured location; file creation and failure cases are tested.                         |
| Composition       | Generated DI composes logging and its configuration; invalid graphs, singleton identity, disposal and failure cleanup are tested.      |
| Producer behavior | No output I/O on producer threads; disabled messages avoid unnecessary formatting; behavior under a full queue is explicit and tested. |
| Resource lifetime | Logging and file resources have explicit ownership; normal shutdown drains according to the documented contract.                       |
| Regression        | Both existing Sandbox triangle scenes remain working, with Vulkan diagnostics and window lifecycle verified.                           |
| Deployment        | No unapproved dependencies; preserve Native AOT compatibility and report any unverified publish paths.                                 |

## Open implementation choices

- DI generator implementation details and approved compiler tooling
  references; defer additional lifetimes and configuration features until
  actual consumers require them.
- Selection among statically known implementations without runtime reflection
  remains an ADR 0011 requirement when an actual consumer needs it, not a
  prerequisite for First Cube.

## Deferred performance work

Logging performance benchmarking and tuning are not milestone exit conditions
or scheduled prerequisites for First Cube. Keep the correct, tested baseline
and profile representative workloads when a concrete performance problem or
unmet performance requirement arises. If logging is a meaningful contributor,
measure the relevant costs, compare candidate changes, and verify their impact
on the actual workload according to [ADR 0004](../decisions/0004-performance-policy.md).
No quantitative performance guarantees have been established.

## Non-goals

No physical file system abstraction, asset pipeline, virtual or packed file
system, mount system, console port, metrics or profiling subsystem, log
analytics, distributed logging, or
custom unsafe queue without comparative evidence. No general-purpose DI
container feature parity or runtime discovery. Do not start First Cube
step 3.2 until this milestone is complete.

## Implementation evidence

On 2026-12-22, after adopting direct .NET file I/O, the remaining solution
built in Debug and Release with SDK 11.0.101 using
`dotnet build SKALD.slnx -c <configuration> --disable-build-servers -m:1`.
Both builds completed with zero warnings and errors. This checks the
solution configuration, not logging or DI behavior.

On 2026-12-22 the logging baseline (step 2) was implemented as described in the
[logging project](../../src/Logging/Skald.Logging/README.md), following the
owner-approved plan based on the ZLogger research (step 1), with the test setup
of [ADR 0013](../decisions/0013-testing-framework.md). On Windows x64 with SDK
11.0.101:

- The solution built in Debug and Release with zero warnings and errors.
- `dotnet test --solution SKALD.slnx` discovered and passed 54 test cases in
  each configuration. The Release test executable also passed 100 consecutive
  runs, and Rider discovered and passed the same 54 cases.
- The tests cover filtering, formatting, concurrent producers and order,
  overload, oversized messages, exception text truncation, file policy, output
  failures and their warnings, and shutdown, including racing submissions.
- A build with AOT compatibility analyzers enabled reported no warnings. No
  Native AOT publish has exercised the library, and no performance has been
  measured.
- No application uses the logger yet, so the storage location item of step 2
  stays open. File creation, ownership, paths and I/O failures are implemented
  and tested through `LoggingOptions.FilePath`.

Later on 2026-12-22 the baseline was revised after an independent review:
exception text that does not fit at all is reported in the output, rejections
wake an idle consumer, and tests release blocked output when they fail. On the
same setup, both configurations built without warnings, all 64 test cases
passed, and each test executable passed 100 consecutive runs. The limitations
above still apply.

On 2026-12-22 local graph generation, the first of three increments of step 3,
was implemented as described in the
[dependency injection project](../../src/DependencyInjection/Skald.DependencyInjection/README.md).
On Windows x64 with SDK 11.0.101 and Roslyn 5.12.0:

- The solution built in Debug and Release with zero warnings and errors, and
  all 187 test cases passed in each configuration, 123 of them for dependency
  injection.
- The tests cover valid graphs and generated code, compile-time diagnostics,
  aliases, factories, disposal order, and cleanup after failures.
- The items of step 3 stay open. Modules, parent containers and use by an
  application are not implemented, and no Native AOT publish was exercised.

Later on 2026-12-22 local graph generation was revised after an independent
review: `dynamic` dependencies are rejected, nullable annotations are checked
for registered services as well as inputs, and registrations accept an explicit
property name. On the same setup, both configurations built without warnings and
all 260 test cases passed, 196 of them for dependency injection. The limitations
above still apply.

Later on 2026-12-22 modules and parent containers, the second increment of step
3, were implemented. On the same setup:

- The solution built in Debug and Release with zero warnings and errors, and
  all 334 test cases passed in each configuration, 270 of them for dependency
  injection.
- The tests compile modules, containers and their children into separate
  assemblies, including against reference assemblies, and run the result. They
  cover hidden internal services, shared instances, construction and disposal
  order, cleanup after failures, conflicts, cycles and missing dependencies.
- A temporary solution of four projects outside the repository built and ran
  with ordinary project references.
- Use by an application and a Native AOT publish are still open, as are the
  remaining items of step 3. The increment awaits an independent review.

Later on 2026-12-22 this increment was revised after an independent review:
unsupported generic parents produce an error instead of an endless analysis, and
the generator checks the form of marked properties in other assemblies. On the
same setup, both configurations built without warnings and all 346 test cases
passed, 282 of them for dependency injection. The revision awaits a second
review.

On 2026-12-23, after the review accepted the second increment, `Skald.Sandbox`
became the first consumer of generated composition, the third increment of step
3. `SandboxContainer` composes the options, the logging runtime and the logger.
The owner chose the storage policy: a new file per run in the `logs` directory
next to the executable, without deletion of old files. On Windows x64 with SDK
11.0.101:

- The solution built in Debug and Release with zero warnings and errors, and
  all 346 test cases passed in each configuration.
- `dotnet publish` with Native AOT succeeded without warnings. The published
  executable ran both scenes, two instances at once, and minimize, restore,
  resize and close. Failures inside a scene reach the log; a log file that
  cannot be created is reported on standard error. Both exit with code 1.
- With third-party implicit layers disabled, Vulkan validation reported no
  errors for either scene in Debug.
- Neither the generator nor Roslyn is among the runtime dependencies or the
  inputs of the native compiler.
- Selecting between static alternatives stays open until a composition needs it.
  Vulkan, window and vertex buffer diagnostics still use the console and move to
  the logger in step 4. The increment awaits an independent review.

Later on 2026-12-23, after the review accepted the third increment, the
remaining runtime diagnostics moved to the logger (step 4). On Windows x64 with
SDK 11.0.101:

- The solution built in Debug and Release with zero warnings and errors, and
  all 346 test cases passed in each configuration.
- Both scenes ran in Debug, Release and as a Native AOT executable published
  with `-p:PublishAot=true`. Minimize, restore, resize and close were checked in
  Debug and with Native AOT. In every run the log file and the console output
  were identical and nothing was written to standard error.
- Messages of the Vulkan loader and validation layer reach the log file with
  their severity and type, including those during instance creation. With
  third-party implicit layers disabled there were no validation errors; with
  them enabled, the known errors caused by an overlay were logged.
- A temporary program outside the repository confirmed that the callback context
  is released after successful use and after failures in instance creation and
  surface creation, and that callbacks after the end of logging are harmless.
- Validation callbacks exist only in Debug builds and are therefore not verified
  with Native AOT. There are no automated tests for the Vulkan backend or the
  sandbox. The rendered images were not compared.

The final independent review on 2026-12-23 found no actionable issues in the
integration. It inspected source, existing logs, dependency manifests and the
native compiler inputs; the implementation agent's runtime verification was
not independently repeated. Runtime Infrastructure is complete for the current
Windows scope. Resume First Cube step 3.2.
