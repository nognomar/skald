# SKALD — Agent Instructions

## Project direction

- SKALD is an in-house game engine for our own games, not a general-purpose engine or commercial SDK.
- Both the engine and gameplay code target C# and .NET 11. Use native interop where necessary; prefer Native AOT where appropriate.
- Implement what the games actually need. Avoid speculative features, premature abstractions, and unnecessary dependencies.
- Keep systems modular and maintainable. Do not hard-code current game assumptions into reusable engine systems when a straightforward alternative exists.
- Do not introduce major architectural decisions or change established project direction without discussing them with the project owner.
- Do not treat a proposed technology or design as an accepted decision.

## Working in the repository

- Keep directory-specific instructions in the closest relevant `AGENTS.md`; do not repeat inherited rules.
- Inspect existing code, conventions, and documentation before making changes. Keep changes focused on the requested scope and preserve unrelated work.
- Ask before adding external dependencies. External SDKs and development tools are installed by the project owner, not by agents. Report missing tools instead of installing them.
- Keep development dependency configuration in `deps/config.json` and installed SDKs and tools under ignored `deps/.installed/`. Preserve `.local/` for disposable working data; see `docs/decisions/0012-repository-local-development-dependencies.md`.
- Use configured harness hooks for automatic tool activation; otherwise run `./activator.ps1` in the same PowerShell invocation as the tool. Do not hard-code version-specific executable paths or fall back to global tools. For hook verification, invoke the managed tool directly without manual activation.
- Isolate third-party dependencies in their integration projects. Production consumers use SKALD-owned contracts and must not depend on external types or APIs owned by another subsystem. Skald.Sandbox may use dependency-specific types for technical experiments; see `docs/decisions/0010-third-party-dependency-isolation.md`.
- The project owner controls Git history and the index until a different workflow is explicitly agreed. Do not stage, unstage, commit, push, create or switch branches, rewrite history, or discard changes. Read-only Git inspection is allowed.
- Use LF line endings for text files on every platform, as configured in `.gitattributes` and `.editorconfig`. Declare actual binary file formats explicitly as `binary` in `.gitattributes` when introduced; add only necessary exceptions to the defaults.
- Use JetBrains Rider's default C# code style as the baseline, including its default file and type member layout. Shared overrides are defined in `.editorconfig`; use braces for control statements and do not compress multiple statements onto one line. Apply the relevant formatting and verify code after changes.
- C# namespaces reflect logical responsibilities, not physical directory layout. Do not change namespaces merely to match folders or when moving files between folders.

## MSBuild configuration

- Use the .NET SDK selected by the root `global.json`. Allow patch updates within the configured SDK feature band, but change feature bands or major/minor versions only by updating the shared configuration with the project owner.
- Put settings shared by all projects in the root `Directory.Build.props`, including `TargetFramework`. Do not repeat inherited settings in `.csproj` files. Put settings shared by a subsystem or group of projects in its directory-level `Directory.Build.props` only when needed.
- A nested `Directory.Build.props` must import the nearest ancestor file before its local property groups, using `<Import Project="$([MSBuild]::GetPathOfFileAbove('Directory.Build.props', '$(MSBuildThisFileDirectory)../'))" />`. This preserves inheritance rather than replacing the root settings.
- Keep `.csproj` files limited to project-specific settings (such as output type or assembly name), project references, package references, and items. Do not override common or group settings there merely to repeat defaults.
- Use the SDK's centralized artifacts layout under the repository root `.build/` for build, intermediate, publish, and package outputs. Keep project filenames unique across the repository (case-insensitively) to avoid artifact collisions; do not define local `bin` or `obj` paths.
- Manage NuGet versions centrally in `Directory.Packages.props`. Use `PackageReference` without a version in project files. If a group requires a different package version, import the nearest parent `Directory.Packages.props` before overriding its `PackageVersion` items in the group's props file. Keep Native AOT and unsafe compilation opt-in at the applicable scope.

## Quality and verification

- Agree with the project owner on the test framework and test project setup before adding a test project. Avoid temporary test runners in the repository.
- Treat correctness and maintainability as baseline requirements. Verify changes with relevant builds and tests; a bug fix should include regression coverage where practical.
- Do not claim that a change was verified unless the relevant check actually ran and passed. Report skipped or blocked checks and known limitations.
- Do not optimize on intuition alone. Establish correctness, compare against a baseline using representative benchmarks, and justify the trade-off with measured results.
- `unsafe` C# is permitted for necessary native interoperability and for optimizations with demonstrated worthwhile benefits. Do not use it merely because it might be faster. Performance-oriented unsafe code requires correctness tests and comparative benchmarks.

## Knowledge and skills

- Keep repository-wide instructions concise. Record subsystem-specific rules in nested `AGENTS.md` files, durable technical decisions in scoped documentation, and repeatable workflows in skills.
- Use `docs/roadmap.md` and the relevant milestone document to establish current scope. Record owner-approved architectural and engineering decisions in `docs/decisions/`; do not treat unresolved roadmap questions as accepted decisions.
- The shared skill catalog and harness integration convention are in `.ai/README.md`. Load only the skills and references relevant to the task. Use the canonical source if automatic discovery is unavailable or the discovered copy is stale.
- Use `skald-dotnet` for C#/.NET implementation or refactoring and `skald-verify` to verify changes to code, automation, build configuration, or shared skills.
- Write committed project instructions and technical documentation in English. Communicate with the project owner in their preferred language.
