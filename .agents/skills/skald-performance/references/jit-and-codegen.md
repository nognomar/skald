# JIT, code generation and runtime tuning

The following are potential codegen techniques, not requirements for general C# style. Use clean baseline code and apply these only where profiling identifies a material CPU hot path.

## Diagnose codegen

- Inspect the actual deployment configuration and architecture. CoreCLR tiering, dynamic PGO, OSR, precompiled code and inlining can produce several versions of a method. Compare the code that actually executes in the scenario, not an early tier. Measure cold start separately from steady state.
- Check assembly only after profiling identifies a useful method. Look for redundant bounds checks, repeated loads, register spills, unexpectedly large methods, missed inlining or hoisting, and poor locality. Sampling attribution can point to adjacent instructions.
- JIT disassembly switches such as process-scoped DOTNET_JitDisasm, DOTNET_JitDisasmSummary and DOTNET_JitStdOutFile can be useful on CoreCLR; verify supported switches against the installed SDK. Scope to the application process, not the build host. Disassembly runs are diagnostic, not acceptance timing runs.
- Native AOT requires inspection of generated native code, not CoreCLR tiering diagnostics. Confirm actual publish options and tool support.

## Candidate improvements

- Prefer ordinary loops that expose bounds and lengths clearly. Accumulate local counters and write back once only when intermediate observations and effects are not part of the contract. Cache invariant field/array references in synchronous loops when safe; do not retain redundant state across await.
- Simplify computed slicing or bounds expressions only if the actual compiler misses an optimization and equivalent behavior is demonstrated. Prefer readable range syntax when codegen is equivalent.
- Reordering indexes, stores or merging adjacent writes can change exception ordering, aliasing, atomicity, or memory visibility; preserve these or explicitly prove they are irrelevant.
- Extract infrequent slow paths where this improves hot code, but evaluate lost inlining or escape analysis. Passing hot locals by ref can affect register allocation. Do not force AggressiveInlining or AggressiveOptimization by default; compare them only for observed problems.
- Use static readonly flags only for genuine immutable process-wide configuration. Do not convert reloadable player options into process constants for a possible branch optimization.
- Large generated methods can inflate native code and degrade compiler analysis. Split based on actual code size and measurements, rather than changing JIT limits globally.

## Runtime switches

- Default to the standard runtime configuration. Compare Workstation and Server GC, adaptive heap behavior, pause patterns, ThreadPool behavior, tiered compilation or PGO only where the workload warrants it.
- Keep each knob experiment process-local and reproducible. Record the exact SDK, runtime, switch, value, CPU, deployment mode, and workload. Check numeric units/encoding in current official documentation; they differ between environment variables and project settings.
- Never copy all upstream tuning knobs into shared MSBuild configuration. Do not disable memory-execution protections or global system safeguards for profiler convenience. Prefer safer supported tools.
- Keep invariant globalization off unless the product's actual locale requirements permit the behavioral change. Setting it only in a benchmark invalidates comparisons against a differently configured real application.
- Do not draw conclusions about Native AOT from CoreCLR JIT-only switches.
