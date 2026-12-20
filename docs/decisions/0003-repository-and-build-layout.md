# ADR 0003: Repository and build layout

**Status:** Accepted  
**Recorded:** 2026-12-21

## Context

The engine needs independent, testable .NET projects without requiring separate solutions, repeated configuration, or package publishing for internal references. Building from the repository root should be straightforward; build outputs must not pollute each source directory.

## Decision

- Maintain one root `SKALD.slnx` with modular projects. Use `ProjectReference` for internal project dependencies and keep project boundaries tied to actual responsibilities. Place engine projects in `src/`; add dedicated test and benchmark areas when needed.
- Set shared settings in `Directory.Build.props`, allow directory-local props to override group-specific settings by importing the nearest parent, and keep `.csproj` files specific to their individual projects.
- Manage NuGet versions in `Directory.Packages.props`. Disable project-level package version overrides; group-specific version changes belong in inherited group props.
- Select SDK `11.0.101` with patch roll-forward within its feature band and no preview SDKs. Future feature-band or major/minor updates require an agreed configuration change.
- Use the .NET SDK artifacts layout under root `.build/` and unique project filenames. Ignore generated outputs. Normalize text to LF and explicitly declare binary formats.

## Consequences

- Projects can be built individually or through the root solution without duplicating shared settings.
- Separate output directories avoid collisions between uniquely named projects and build configurations.
- Nested configuration must preserve inheritance. Avoid adding a solution, project group, or local property file before there is a need for it.
- The actual project-wide rules live in the repository configuration and [AGENTS.md](../../AGENTS.md), not duplicated in individual projects.
