---
name: skald-benchmark
description: Plan and execute reproducible SKALD performance experiments and compare correct baselines with candidates. Use for frame deadlines, rare hitches, allocations, GC, CPU/GPU timings, profiling, throughput, contention, logging saturation, startup, and unsafe optimization evidence. Prioritize representative engine workloads and tail behavior over microbenchmark summaries.
---

# SKALD benchmark and profiling workflow

Use ADR 0004 and `skald-verify` for correctness. Use `skald-performance` for candidate techniques. Performance experiments must answer a concrete question, not manufacture a favorable number.

## 1. Establish the contract

- Identify the operation, workload, timing boundary and target. Use the actual required frame or subsystem budget; do not assume every subsystem owns the entire frame or every game targets 60 FPS.
- Specify result equivalence, resource ownership, permitted numeric tolerance and determinism requirements before benchmarking. Reuse input, seed, event sequence and relevant workload state; compare resulting state/output and ordering when required. Keep replay inputs separate from wall-clock measurement.
- Define rejection criteria for latency, deadline misses, tails, memory, output loss or other material regressions before seeing the result. If no approved numeric target exists, report baseline/candidate observations and ask for the decision rather than inventing a budget.
- Run relevant correctness and regression checks for both implementations. An invalid result is not a performance win.

## 2. Choose representative workloads

- Prefer a repeatable in-engine scenario or focused harness with the real data sizes, thread model, concurrency and lifecycle. Exercise steady state, bursty work, resize/load transitions, startup and shutdown as relevant; separate these phases without quietly excluding player-visible hitches.
- For frame workloads, capture the timeline of consecutive frames and repeat independent runs. Choose a run length able to observe the suspected cadence of rare stalls, periodic jobs, GC or streaming events. Do not average many iterations into one sample in a way that conceals deadline misses.
- Use fixed inputs and seeds for reproducibility, not artificial pacing that masks backlog. If work arrives at scheduled times, measure scheduled-to-completion latency or deadline misses, including queued/waiting work; do not omit periods in which the system could not accept work.
- For concurrent producers, reproduce realistic rates, producer counts, sink speeds, overload, and drain. Compare delivery/loss counts as well as latency.
- Microbenchmarks are useful for isolating a proven hot operation, but cannot establish stable frame pacing. BenchmarkDotNet is an optional candidate for isolated CPU questions, not a required framework or substitute for end-to-end measurements. No dependency is approved by this skill.

## 3. Record and control conditions

Record the SDK/runtime, commit or diff, build/publish configuration, target CPU/OS/GPU/driver, relevant options, input/seed, scenario, measurement boundaries, frame/operation count, runs, and tool versions. Use matching hardware, display/VSync and pacing modes, power/thermal conditions, and comparable background load. Do not change global settings or tools without approval.

Separate warmup from the timed steady-state experiment when appropriate; measure cold start and first-use stalls explicitly if they affect the player. Avoid unequal warmup, dead-code elimination, constant-folding of unrealistic fixed inputs, and measuring setup or output unintentionally. Use a monotonic clock (e.g. Stopwatch.GetTimestamp) or calibrated GPU timestamps where appropriate. Collect raw samples with
bounded or preallocated buffers; move formatting and file output outside measured paths. Validate instrumentation overhead. Run timing separately from heavy profiling when it perturbs the result.

## 4. Measure latency, not just throughput

For frame or deadline-sensitive work, retain individual ordered samples and report:

| Metric                                                                      | Purpose                                                                                             |
|-----------------------------------------------------------------------------|-----------------------------------------------------------------------------------------------------|
| Frame/operation count, duration and independent run count                   | Interpret coverage and rare event frequency.                                                        |
| p50, p95, p99; p99.9 only when the sample size makes it meaningful          | Show the latency distribution; state percentile calculation consistently.                           |
| Maximum and worst observed events                                           | Expose hitches hidden by percentiles; investigate rather than discard.                              |
| Missed deadlines: count, rate, lateness, longest consecutive run            | Measure actual compliance, including recurring bursts.                                              |
| Timeline and intervals between hitches                                      | Identify periodic stalls and clustering.                                                            |
| CPU frame/update/render and GPU durations where meaningful                  | Distinguish compute, waits, present/pacing, and GPU bottlenecks; GPU execution may be asynchronous. |
| Allocated bytes/rate, GC count and pause durations; memory high-water marks | Correlate memory pressure with stalls, accounting for managed/native/GPU memory as relevant.        |

A p99 improvement does not prove hitch-free behavior: one slow frame in 1,000 can be invisible at p99 and still recur about every 8.3 seconds at 120 FPS. Do not merge frame durations into per-iteration medians or use percentiles alone as pass/fail criteria. Keep per-run outcomes and raw timing sequences; identify worst events and compare their frequency across runs. If no deadlines are missed in observed data, state
the duration and sample count, not a guarantee of future behavior.

For non-frame work choose appropriate metrics: startup time (cold and warm), queue depth and delay, I/O bytes and completion latency, worker utilization, or throughput at a specified load. Logging needs enabled and disabled producer latency, allocations, contention, delivered/dropped messages, saturation, and shutdown drain. Report CPU work and end-to-end latency where both matter.

## 5. Diagnose bottlenecks

- Begin with inexpensive runtime counters and subsystem timing: allocation rate, pause time, completed work, queue depth, lock contention, and thread-pool starvation.
- Use repository-managed dotnet-counters, dotnet-trace, dotnet-stack or equivalent supported tooling for managed triage. EventPipe coverage differs by version, platform, and deployment mode; do not treat missing samples as proof of absence.
- On Windows prefer available managed/native timing or trace tools appropriate to the workload, and GPU timestamp queries or GPU tools for graphics. Linux perf and flame graphs are optional target-specific tools; do not require Linux or install tools automatically. Use symbols matching the actual runtime.
- Consult `skald-performance/references/jit-and-codegen.md` when actual hot machine code is relevant. Verify current tool options; avoid intrusive or security-weakening changes. Profile separately from acceptance timing.

## 6. Compare baseline and candidate

Compare identical workload contracts and equivalent configurations. Alternate or repeat baseline/candidate runs as appropriate to expose machine drift; report run-to-run variability. Change one meaningful variable at a time, keep warmup and measurement windows comparable, and retain raw data. Do not hide failed or unusually slow runs; investigate anomalies, state exclusions and reasons. If evidence is inconclusive,
keep the simpler correct baseline or obtain more evidence.

For unsafe or specialized optimizations, document invariants, correctness tests, failure cases and representative performance benefits. An improvement on a synthetic microbenchmark is not enough to claim acceleration of an entire subsystem or game.

## 7. Handoff

Record artifacts (e.g. traces, raw frame timelines, and reports) under ignored `.local/` when temporary, and reusable test/benchmark source in an approved repository location. Do not commit generated traces. Include:

- Hypothesis, baseline and candidate, workload, deadline, environment and exact commands.
- Correctness results and measured deployment configuration; distinguish unsupported checks.
- Per-run results, comparison, tail and deadline metrics, memory/throughput trade-offs, and links or paths to raw data.
- Conclusion: keep/reject/inconclusive, with concrete evidence and limitations; never claim unmeasured improvement or deterministic timing.

## Provenance

The profile-first and comparative measurement approach is adapted in part from EgorBo's [BlazingFastDotnet](https://github.com/EgorBo/BlazingFastDotnet), revision `21b6165c2e193fbb696f3531ebc853393c2c2486` ([MIT license](LICENSE)). Frame pacing, deadline and replay requirements are SKALD-specific additions.
