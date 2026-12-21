# SKALD Shared AI Infrastructure

This directory contains the harness-agnostic AI infrastructure shared by SKALD agents. Harness-specific discovery directories are generated adapters, not canonical sources.

## Shared skills

Use a harness-neutral source of truth under `.ai/skills/<skill-name>/`. Each skill will contain a `SKILL.md` with standard YAML `name` and `description` metadata, and may bundle scripts and supporting references when needed. Skills must be usable without assuming a particular model, harness, or MCP server; harness-specific adaptations belong outside the canonical workflow.

### Skill catalog

An implemented skill has a canonical `SKILL.md`; automatic discovery depends on synchronized harness projections. Implement planned skills as their workflows become concrete; do not invent project tools or commands in advance.

| Skill                                                  | Status      | When to use it                                                                                                                                                          |
|--------------------------------------------------------|-------------|-------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| `skald-design`                                         | Planned     | Plan nontrivial changes, evaluate architectural trade-offs, define acceptance criteria, and document approved decisions.                                                |
| [skald-dotnet](skills/skald-dotnet/SKILL.md)           | Implemented | Implement C#/.NET code using established SKALD conventions, including API design, resource ownership, concurrency, and AOT compatibility where relevant.                |
| [skald-verify](skills/skald-verify/SKILL.md)           | Implemented | Determine and run the appropriate build, test, and regression checks for a change; report actual results.                                                               |
| `skald-review`                                         | Planned     | Independently review a patch for correctness, regressions, architectural violations, maintainability, and missing tests; report findings before changing code.          |
| [skald-performance](skills/skald-performance/SKILL.md) | Implemented | Investigate and tune .NET engine hot paths, memory, concurrency, I/O, SIMD, and generated code using workload-specific techniques.                                      |
| [skald-benchmark](skills/skald-benchmark/SKILL.md)     | Implemented | Establish correctness and measure representative workloads, frame deadlines, tail latency, and baseline/candidate performance.                                          |
| `skald-native-interop`                                 | Planned     | Work on native API bindings, ABI compatibility, resource lifetimes, memory ownership, and interop correctness. Introduce when the first native integration requires it. |

Add subsystem-specific skills only after real recurring workflows emerge. Do not create skills merely to restate general programming knowledge or rules already covered by `AGENTS.md`.

## Harness integration

Keep `AGENTS.md` as the single source of project instructions. Use directory-local files to scope rules. Loading the applicable root and directory-local instructions is the responsibility of the harness; project instructions and skill workflows assume this context is already available. Codex reads `AGENTS.md` directly; recent Claude Code versions can also read it directly. Configure Claude Code to read AGENTS.md (and
keep it enabled if local Claude instructions exist). For older Claude versions, a `CLAUDE.md` containing an `@AGENTS.md` import in the same directory is a compatibility adapter, not a second source of instructions.

Use generated, byte-identical skill directories for native discovery:

| Harness | Project skill discovery directory |
| --- | --- |
| Codex | `.agents/skills/` |
| Claude Code | `.claude/skills/` |

Canonical sources and generated projections will be tracked in Git so that a fresh checkout or remote session has the skills without an additional setup step. Copy the complete skill directory, including supporting files, into each discovery location. Do not rely on symbolic links, junctions, global installations, or network downloads.

The synchronization and verification command is a dependency-free .NET file-based application at `scripts/csharp/sync_skills.cs`. Run it from the repository root:

```sh
dotnet run --file scripts/csharp/sync_skills.cs
dotnet run --file scripts/csharp/sync_skills.cs -- --check
```

The first command copies new and changed files and removes obsolete managed files. The second checks for drift without writing to the repository. Exit codes: `0` success/up to date, `1` drift in check mode, `2` invalid input, conflicts, or I/O errors. `--root PATH` optionally selects another checkout.

The manifest `.skald-skill-sync.json` in each generated skill directory records the SHA-256 hashes of managed files. Commit these manifests with the generated packages. Synchronization preflights both targets before writing, rejects unmanaged package collisions and local modifications, preserves unrelated skills, and verifies the resulting files. Missing managed files can be restored. It rejects symbolic links and reparse points. It does not stage, commit, or push changes. An interrupted or failed filesystem write is not a multi-target transaction; inspect the reported error and reconcile affected files before retrying if needed.

To keep validation dependency-free, canonical SKILL.md front matter is restricted to `name` and `description` fields. Use plain or quoted single-line scalars, or an indented YAML block for descriptions. The name must match its package directory, and the description must be nonempty and at most 1024 characters. Full YAML and additional metadata fields are not supported yet. Package contents are copied byte-for-byte; write canonical text files with LF line endings before synchronizing so that Git's LF normalization does not invalidate the generated hashes. Explicitly declare binary asset formats in `.gitattributes` before introducing them.

Edit only the canonical skill package. Regenerate its projections and verify them before handing the change to the project owner. If a harness directory is not writable, report the limitation and let the owner run the synchronization locally. Do not attempt to bypass sandbox restrictions.

For a harness that does not support native discovery, open the relevant canonical `SKILL.md` and follow its references manually. Confirm native discovery in a new session after adding the first skill or integrating a new harness.

An empty canonical skill catalog does not create projection directories or manifests until there is something to synchronize.

## Codex environment hook

The project configuration `.codex/hooks.json` invokes the Windows PowerShell
adapter at `scripts/powershell/codex_activator.ps1`. In Codex Desktop,
open Settings → Hooks, review the project hook (initially disabled with
`Need Review`), and enable it. Project trust alone does not enable a new hook.

The hook prefixes local PowerShell commands inside the checkout with the
repository activator in the same shell process. It preserves the original
command and other tool arguments and does not parse or validate tool-specific
arguments. Remote commands and explicitly selected non-PowerShell 7 shells
are not rewritten. Codex requires `permissionDecision: allow` for a
`PreToolUse` rewrite; sandbox and approval settings are not changed.
If activation cannot complete, the owner runs bootstrap in a regular terminal
outside the harness. Use manual activation for harnesses without the hook.

Run `scripts/powershell/test_codex_activator.ps1` for isolated hook-protocol
tests. To verify the actual harness, request bare `glslc --version` and
`(Get-Command glslc).Source` without manual activation. The path must be under
`deps/.installed/`; a matching global tool version is not sufficient.

On 2026-12-21, the owner confirmed successful `glslc --version` execution in
a fresh Codex Desktop session after reviewing and enabling the hook in Settings
→ Hooks. The output included the repository activation message and the pinned
SDK's compiler version. The broader command prefix implementation is covered
by protocol tests; retest it in a fresh Desktop session after changes.

## Claude Code environment hook

The shared project configuration `.claude/settings.json` invokes the Windows
PowerShell adapter at `scripts/powershell/claude_activator.ps1`. Do not
duplicate this registration in `.claude/settings.local.json` or user settings.
Claude Code reloads hook settings during a session; a fresh session is not required.

The hook prefixes `PowerShell` tool commands inside the checkout with the
repository activator in the same shell process, so the environment is
recomputed for each command. It preserves the original command and other tool
arguments and does not parse or validate tool-specific arguments; activation
correctness is the activator's responsibility. `Bash` tool commands, commands
started by other tools such as `Monitor`, and commands outside the checkout are
not rewritten; use the PowerShell tool for repository-managed tools. The hook
returns no permission decision, so Claude Code evaluates permission rules
against the rewritten command. If activation cannot complete, the owner runs
setup in a regular terminal outside the harness.

Run `scripts/powershell/test_claude_activator.ps1` for isolated hook-protocol
tests. To verify the actual harness, run bare `glslc --version` and
`(Get-Command glslc).Source` without manual activation. The path must be under
`deps/.installed/`; a matching global tool version is not sufficient.

On 2026-12-21, an earlier version of this hook was verified in Claude Code
2.1.353 (Claude Desktop Code tab, `auto` permission mode): bare `glslc` and the
.NET diagnostic tools resolved to `deps/.installed/`, and the environment was
recomputed for each command. The same day, the simplified PowerShell-only
adapter registered in `.claude/settings.json` was confirmed in a fresh session (`auto` permission mode): bare `glslc` and `dotnet-counters` resolved to
`deps/.installed/`, `VULKAN_SDK` and `SKALD_ACTIVE_ROOT` pointed to the
checkout, Bash commands were not activated, and a rewritten command preserved
its output and exit code. Behavior in other permission modes, where allow rules
must match the rewritten command, remains to be verified.

## References

- [Codex skills](https://developers.openai.com/codex/skills)
- [Codex project instructions](https://developers.openai.com/codex/guides/agents-md)
- [Claude Code skills](https://code.claude.com/docs/en/skills)
- [Claude Code project instructions](https://code.claude.com/docs/en/memory)
