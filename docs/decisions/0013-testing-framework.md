# ADR 0013: Testing framework

**Status:** Accepted

**Recorded:** 2026-12-22

## Context

Runtime Infrastructure introduces concurrent code whose ordering, overload and
shutdown behavior needs maintained regression tests. The repository had no test
project or framework.

## Decision

- Use xUnit.net v3 with Microsoft.Testing.Platform (MTP) v2. Test projects
  reference `xunit.v3.mtp-v2`, pinned centrally in `Directory.Packages.props`.
- Select MTP as the `dotnet test` runner in `global.json`. VSTest is not used.
- Place test projects under `tests/`, mirroring the subsystem layout of `src/`,
  and register them under `/Tests/` in `SKALD.slnx`. Production projects must
  not reference test packages.
- Prefer testing public contracts. Grant `InternalsVisibleTo` to the exact test
  assembly when a deterministic test needs an internal boundary.
- Obtain owner approval before adding other test packages, coverage tooling or
  shared test infrastructure.

## Rationale

MTP builds each test project as an ordinary executable that runs with
`dotnet test`, directly or from the IDE, without a separate test host. The
single package includes the assertion library and analyzers.

## Consequences

- Run one project or the whole solution from the repository root:

  ```sh
  dotnet test --project tests/Logging/Skald.Logging.Tests/Skald.Logging.Tests.csproj
  dotnet test --solution SKALD.slnx
  ```

- xUnit analyzers run in the build and are subject to the repository's
  warnings-as-errors policy.
- The package brings in Microsoft's MTP telemetry extension. Set
  `TESTINGPLATFORM_TELEMETRY_OPTOUT=1` to opt out; the repository does not
  configure this.
- `Skald.Logging.Tests` is the first test project. Native AOT test execution
  and CI are not covered by this decision.
