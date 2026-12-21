# ADR 0012: Repository-local development dependencies

**Status:** Accepted

**Recorded:** 2026-12-21

## Context

Build and diagnostic tools currently depend on SDKs and executables installed
on the developer's machine. Their location and version can vary across
checkouts, machines and agent sessions. The repository needs a reproducible
development environment while keeping disposable work separate from installed
dependencies.

## Decision

- Keep dependency configuration in the tracked `deps/config.json`. The
  root `global.json` remains the authority for the required .NET SDK and
  its roll-forward policy; NuGet package versions remain centralized in
  Directory.Packages.props.
- Store locally installed SDKs, tools and their persistent supporting caches
  under ignored `deps/.installed/`. Keep versioned SDK directories distinct.
  Do not place required installed dependencies under `.local/`, which is
  disposable scratch space; `.build/` remains generated build output.
- Keep `deps/` itself tracked so that approved redistributable or otherwise
  authorized distributions may be added under `deps/distr/` when needed.
  Review the applicable license and binary Git configuration before adding
  any distribution.
- Provide an explicit, owner-invoked bootstrap workflow that validates the
  configured .NET SDK and pinned dependency versions, downloads or installs
  missing components, checks integrity, and is idempotent. Prefer SDKs and
  tools that can reside within the checkout without global installation.
- Describe dependency-specific installation validation in `deps/config.json`,
  including required files, file trees and optional non-mutating executable
  probes. Bootstrap interprets these rules rather than hard-coding each
  dependency's validation criteria.
- Ordinary builds and agent verification should not implicitly install or
  update dependencies. Resolve tools from the configured repository-local
  installation, report missing or incompatible dependencies, and let the
  owner run bootstrap. Do not silently use a different globally installed
  version.
- Provide idempotent, process-local PowerShell activation for interactive and
  agent use of repository-managed SDKs and diagnostic tools. Agents activate
  in the same shell invocation as the tool, without assuming persistent shell
  state. Activation resolves configured versions without installing tools or
  changing machine/user environment settings; ordinary builds remain independent
  of activation.

## Consequences

- The initial manifest records the already selected Windows x64 Vulkan SDK
  version and its published installer SHA-256. It does not implement an
  installer or select any .NET diagnostic tool versions.
- The exact bootstrap script, installer arguments, local environment
  activation, caches, and build integration must be implemented and verified
  separately. LunarG's copy-only installation and .NET tool-path are
  candidates; verify actual behavior and filesystem/system side effects of
  pinned versions before treating them as portable.
- The GPU driver and other unavoidable system prerequisites remain external
  to the repository; report them explicitly rather than assuming that every
  dependency can be made portable.
- This decision extends the repository layout of
  [ADR 0003](0003-repository-and-build-layout.md) and the owner-managed
  tool policy in [ADR 0006](0006-platform-and-vulkan.md).
