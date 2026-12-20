# ADR 0005: Harness-agnostic agent infrastructure

**Status:** Accepted  
**Recorded:** 2026-12-21

## Context

SKALD is developed with multiple coding-agent harnesses. Separate copies of project knowledge can drift, and loading all subsystem information or workflow detail in every session would waste context. Git write operations must remain under the project owner's control until an alternative workflow is agreed.

## Decision

- Maintain shared agent instructions in root `AGENTS.md`, with directory-specific additions near the affected code.
- Keep canonical agent skill packages under `.ai/skills/`. Generate and verify identical native-discovery projections for Codex and Claude Code using repository automation, without requiring symbolic links or global skill installations.
- Keep deterministic scripts under `scripts/<language>/`, preferring file-based C# programs and `snake_case` filenames. Name script tests by prefixing the original filename with `test_`.
- Keep project instructions and technical documentation in English. Use Rider's default C# code style as the baseline with shared `.editorconfig` overrides.
- Leave Git staging, committing, pushing, branch changes, and history modifications to the project owner.

## Consequences

- Maintain one canonical set of skill content; agents from different harnesses execute the same workflows.
- Verify synchronized projections and report any filesystem permission restriction rather than bypass it.
- Introduce additional skills or automation when recurring tasks justify them. Keep agent workflows and implementation decisions separate from the root instruction set.
- The current implementation and synchronization commands are documented in [the shared AI infrastructure catalog](../../.ai/README.md).
