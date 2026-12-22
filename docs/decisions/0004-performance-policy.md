# ADR 0004: Evidence-driven performance and unsafe code

**Status:** Accepted  
**Recorded:** 2026-12-21

**Revised:** 2026-12-23

## Context

A game engine has latency, throughput, memory allocation, and native interoperability requirements. Unverified optimizations can worsen correctness, maintainability, or real workload performance. A blanket prohibition on unsafe C# would also prevent reasonable interop and measured optimization opportunities.

## Decision

Prioritize functional progress and correctness over speculative optimization. Profile representative engine, game, or editor workloads when a concrete performance problem or unmet performance requirement arises. Prioritize the measured bottlenecks by their effect on the relevant workload, not by isolated benchmark results.

Require correctness and representative comparative measurements for performance-oriented optimizations. Use targeted benchmarks where useful and verify the improvement in the affected workload. Do not require a benchmark suite for every subsystem or milestone. Permit `unsafe` where native interop requires it or where measured benefits justify the trade-offs. Enable it only in the applicable component or scope, not
across the entire engine by default.

## Consequences

- Establish a meaningful baseline, validate both implementations, and measure the relevant workload before claiming an improvement.
- An isolated speedup is not sufficient justification for optimization if the operation contributes negligibly to the actual performance problem.
- Consider allocation, latency, throughput, and complexity trade-offs based on the problem rather than applying one global performance rule.
- Use explicit resource lifetime, memory ownership, and concurrency contracts where relevant.
- Do not introduce pools, custom allocators, or lock-free algorithms merely on the assumption that they are faster.
