---
name: skald-dotnet
description: Develop C# and .NET 11 code for SKALD, including engine and gameplay code, tests, project configuration, and file-based automation. Use when implementing, refactoring, or reviewing C# code, designing .NET APIs, or choosing resource ownership, concurrency, and interop patterns within an approved design.
---

# SKALD .NET development

## Before editing

1. Inspect the root `.editorconfig`, neighboring code, and any relevant accepted technical decisions. For script work, also read `scripts/README.md`.
2. Inspect the actual SDK, project configuration, and existing dependencies. Target .NET 11; use the project's selected language version and supported APIs. Confirm availability before using newly introduced APIs or tooling.
3. Identify the behavior to implement or preserve, the affected ownership/lifetime boundaries, and the smallest testable change. Discuss architectural changes with the owner rather than introducing a new subsystem through a refactor.

## Implementation

- Match Rider's default C# code style and member layout, with `.editorconfig` as the shared override. Use explicit accessibility, braces on control statements, `var` where inference is valid, LF line endings, and readable statement and member spacing. Use normal C# identifier conventions; only automation file names use `snake_case`.
- Keep public contracts narrow and focused. Prefer concrete implementations until a real alternative or boundary requires abstraction. Do not expose internal implementation details solely to ease unit testing.
- Keep concrete implementation types `internal` by default. Use `public` for intentional cross-assembly contracts and entry points. When tests need direct access to implementation types, grant it to the specific test assembly via `InternalsVisibleTo`.
- Rely on nullable reference types for nullability between statically typed SKALD callers. Use runtime null checks at boundaries where values can bypass that contract. Keep validation for requirements the type cannot express, and use one check when it already rejects every invalid form the operation cares about. For example, use a fully qualified path check when that is the actual requirement.
- Make ownership of resources explicit. Identify who releases native handles, pooled memory, subscriptions, and disposable objects, including failure and cancellation paths. Respect existing ownership and thread-affinity contracts.
- For asynchronous work, use async/await and cancellation where the operation supports them. Avoid sync-over-async, unobserved background tasks, and `async void` outside event handlers. Do not introduce asynchronous or parallel execution without a concrete reason.
- Keep allocation and synchronization choices appropriate for the workload. Do not add pools, lock-free structures, or unsafe code for hypothetical performance wins. Use `skald-performance` for workload-specific optimization techniques and `skald-benchmark` for comparative measurements and correctness evidence when making performance-driven changes.
- Respect the established AOT and trimming requirements of the affected component. Do not assume Native AOT is enabled everywhere or introduce runtime code generation or reflection-dependent behavior into an AOT path without checking compatibility.
- When crossing a native boundary, check ABI, calling convention, layout, ownership, and validity of pointers or handles. Necessary interop may use `unsafe`; performance-oriented unsafe code requires tests and comparative measurements. Use `skald-native-interop` once that skill exists for a dedicated integration workflow.
- Do not add new packages, tools, language layers, or test frameworks without the owner's approval. Prefer existing facilities and supported .NET APIs.

## Automation

Use the SDK's file-based C# applications under `scripts/csharp/` instead of introducing a project or a third-party script host for a standalone tool. Pair `script_name.cs` with `test_script_name.cs` when integration coverage is needed. Reuse established scripts and ensure command examples follow the actual filenames.

## Finish

Use `skald-verify` for formatting, builds, tests, and applicable AOT or regression checks. Do not edit unrelated code merely to satisfy formatting, conceal diagnostics, or claim unmeasured performance improvements. Report material design assumptions and limitations.
