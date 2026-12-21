---
name: skald-performance
description: Investigate and improve .NET 11 performance in SKALD engine, gameplay, tools, and native interop. Use for hot paths, allocations, data layout, GC, contention, SIMD, JIT or Native AOT codegen, file I/O, logging, and performance-oriented unsafe changes. Select relevant references and use skald-benchmark for evidence.
---

# SKALD performance engineering

Performance is a property of a measured workload, not a syntax preference. Follow ADR 0004 and use `skald-benchmark` to establish correctness, a comparable baseline, and representative measurements before accepting an optimization.

1. Define the affected subsystem, actual deadline or resource constraint, and correctness contract. Locate the bottleneck; distinguish CPU, GPU, I/O, waiting, and GC.
2. Select only the references relevant to the observed problem.
3. Prefer an appropriate algorithm, data layout, ownership model, and existing optimized .NET API before introducing a specialized implementation.
4. Evaluate the smallest candidate change. Preserve semantics, determinism requirements, resource lifetimes, and thread safety. Keep it only when the evidence justifies the trade-off.
5. Verify correctness and performance in the relevant deployment mode. Do not infer Native AOT results from JIT measurements or assume a runtime optimization survives SDK upgrades.

## References

| Problem                                                | Read                                                           |
|--------------------------------------------------------|----------------------------------------------------------------|
| Allocations, memory locality, collections, value types | [Allocations and memory](references/allocations-and-memory.md) |
| Threading, async, false sharing, contention            | [Concurrency](references/concurrency.md)                       |
| Strings, logging, serialization, file I/O, compression | [Strings and I/O](references/strings-and-io.md)                |
| Compiler optimization, code generation, runtime knobs  | [JIT and codegen](references/jit-and-codegen.md)               |
| Numeric algorithms, vectorization, specialization      | [SIMD](references/simd.md)                                     |
| AOT deployment, interop, portability                   | [Native AOT](references/native-aot.md)                         |

## Guardrails

- Prefer measurable latency and frame deadline compliance over average throughput where the workload is time-critical. A rare hitch can invalidate an otherwise attractive result.
- Determinism means the declared semantic contract holds for equivalent inputs; iteration order, floating-point rounding, hashes, concurrency and platform differences can matter. Do not confuse deterministic results with identical wall-clock timings.
- Safe and readable code is the default, not a ban on native interop, `unsafe`, pooling, or specialized data structures. Performance-oriented changes of that kind require correctness tests, representative comparisons, and documented ownership.
- Treat specific runtime codegen tricks and tuning switches as hypotheses for the selected SDK, CPU and deployment mode. Check actual availability and behavior before applying them. Do not copy .NET 12-only APIs into a .NET 11 project.
- Do not add packages, enable runtime features globally, modify machine settings, or install tools without owner approval. Keep third-party and platform details inside the responsible integration project.

## Provenance

Adapted and substantially reorganized for SKALD from EgorBo's [BlazingFastDotnet](https://github.com/EgorBo/BlazingFastDotnet), source revision `21b6165c2e193fbb696f3531ebc853393c2c2486`. Retain the upstream [MIT license](LICENSE). Upstream guidance is not official Microsoft documentation; its version-specific examples and performance figures are not SKALD measurements. HTTP hosting and ASP.NET-specific advice,
author-specific bans on pooling/unsafe, and .NET 12-only techniques are deliberately excluded.
