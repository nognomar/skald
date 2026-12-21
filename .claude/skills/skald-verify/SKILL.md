---
name: skald-verify
description: Verify SKALD changes with appropriate formatting, builds, tests, regression checks, and skill projection checks. Use after modifying C# code, project or build configuration, automation, tests, or shared skills, and when asked to validate a patch, diagnose a failed check, or establish whether a change is ready for handoff.
---

# SKALD change verification

## Determine the scope

1. Review the task's acceptance criteria. Inspect changed files and existing verification instructions. Read-only Git inspection is allowed; do not alter the index or history.
2. Identify the actual affected projects, scripts, tests, runtime behavior, and required configurations. Discover the repository's current build and test commands rather than assuming a solution, test framework, runner, or benchmark project exists.
3. Select the smallest set of checks that covers changed behavior and affected dependents. For a bug fix, add or update a regression test where practical. Pure documentation changes need only relevant content and link checks; do not run an unrelated build just to report one.

## Select and run checks

| Change                             | Verification                                                                                                                                                                                                                       |
|------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| C# engine or gameplay              | Check formatting and syntax style; build the actual affected project or solution; execute relevant tests and smoke checks.                                                                                                         |
| File-based automation              | Check script formatting; compile or run the affected script safely; run its paired `test_<script>.cs` if present, with isolated fixtures when operations modify files.                                                             |
| PowerShell automation              | Run its paired `test_<script>.ps1` if present; verify process-local environment effects in an isolated shell or fixture.                                                                                                           |
| Build or project configuration     | Build and test affected consumers in the relevant configurations. Check restore, SDK and project reference changes where applicable.                                                                                               |
| Performance or unsafe optimization | Run correctness and regression tests first, then compare against a baseline under representative workloads. Use `skald-benchmark` for the detailed workflow and `skald-performance` for workload-specific optimization techniques. |
| AOT, trimming or native interop    | Exercise the affected publish target or native boundary when relevant and available; a successful ordinary build alone does not verify those paths.                                                                                |
| Shared skills                      | Validate canonical metadata, check generated projections with `sync_skills.cs --check`, synchronize when authorized and writable, then repeat the check.                                                                           |

Run checks from the appropriate working directory and inspect exit status and diagnostics. Prefer explicit project or script paths. Do not execute an automation script with real side effects solely to prove that it compiles; use a safe test, a verification mode, or a build instead.

### Commands available today

From the repository root, select the commands relevant to the change:

```sh
dotnet format whitespace scripts/csharp --folder --verify-no-changes
dotnet format style scripts/csharp/sync_skills.cs --severity info --verify-no-changes
dotnet run --file scripts/csharp/test_sync_skills.cs
dotnet run --file scripts/csharp/sync_skills.cs -- --check
```

Use `dotnet format style` against the actual changed script or project. Rider's member layout requires Rider Code Cleanup or compatible JetBrains tooling; the whitespace check does not verify it. Read `scripts/README.md` for the currently documented commands.

For projection drift, inspect the reported differences, run `dotnet run --file scripts/csharp/sync_skills.cs` if both destination directories are writable, and verify again. An exit code of `1` from check mode means drift; `2` means an error or conflict. Do not overwrite unmanaged files or bypass sandbox restrictions. If synchronization is blocked, give the owner the exact command to run and report native discovery as unverified until a fresh session confirms it.

## Handle failures

- Distinguish compilation failures, test failures, formatting drift, unavailable dependencies, permissions, and missing environment capabilities. Do not silence diagnostics or modify unrelated code to manufacture a passing result.
- Rerun failed checks after fixing the cause. If a check cannot run, try a safe documented alternative where it covers the same requirement; otherwise mark it blocked. Do not treat a narrower fallback as equivalent to the original check.
- Do not install tools, alter global settings, or request a less restrictive environment just to hide a limitation. Report relevant warnings and pre-existing failures separately from failures introduced by the change.

## Handoff

Summarize the commands and outcomes that matter to the task, including passed checks, failures, and blocked or intentionally skipped checks with reasons. State remaining risks and deviations from the acceptance criteria. Never claim that an unexecuted check passed, and leave staging, commits, and pushes to the project owner.
