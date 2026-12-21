# Project Scripts

Repository-wide automation lives under `scripts/<language>/`. Prefer C# and the .NET SDK's file-based application support for new scripts. Other languages can be introduced when justified by the task (for example, PowerShell for Windows-specific automation).

Use the installed .NET 11 SDK to run C# scripts directly, without a dedicated project or a third-party scripting tool:

```sh
dotnet run --file scripts/csharp/sync_skills.cs
```

Run the skill synchronization integration tests from the repository root:

```sh
dotnet run --file scripts/csharp/test_sync_skills.cs
```

Scripts must not modify Git state unless the project owner explicitly changes the repository workflow.

## Development environment setup

Run from the repository root after installing the .NET SDK selected by
`global.json`:

```sh
dotnet run --file scripts/csharp/setup.cs
dotnet run --file scripts/csharp/setup.cs -- --check
```

Setup is owner-invoked, currently supports Windows x64, and accepts installer
licenses on behalf of the person running it. It downloads the pinned Vulkan
SDK installer (or uses a matching file from `deps/distr/`), verifies its
SHA-256, runs LunarG's copy-only mode, and installs the pinned .NET diagnostic
tools with local tool paths. Versions live in `deps/config.json`; .NET SDK
selection remains in `global.json`. Setup does not install GPU drivers or the
.NET SDK itself. The stated Vulkan copy-only environment isolation must still
be verified on the actual installer version.

Installed files live under `deps/.installed/`:

- `sdk/vulkan/<version>/Bin/` (shader compiler, SPIR-V validator and layers).
- `tools/dotnet/<package>/<version>/<command>.exe` (diagnostic tools, using
  the installed .NET runtime with roll-forward allowed when necessary).
- `cache/` (verified SDK installer downloads).
- `nuget/packages/` (repository-local NuGet package cache, shared by project
  restores via `Directory.Build.props` and setup's tool installation).
- `Vulkan.Sdk.props` (generated shader compiler path and configuration hash).

## Environment activation

Use the PowerShell 7 activator (Windows x64) from the repository root:

```powershell
& ./activator.ps1
dotnet-counters ps
glslc --version
```

For independent command invocations, including agents, activate and run the
tool in the same shell using `&&`:

```powershell
& ./activator.ps1 && dotnet-trace --help
```

Activation resolves configured dependency versions, checks installation receipt
and required file presence, prepends their tool directories to process-local
`PATH`, and sets `VULKAN_SDK`, `VK_LAYER_PATH`, and `NUGET_PACKAGES`. It removes
previously managed paths on reactivation or switching checkouts. It does not
install or perform full integrity verification. Use setup `--check` for that.
Builds and setup work independently of activation. To close an activated
environment, close the shell; no user or machine settings are changed.

Run activation regression tests with:

```powershell
& ./scripts/powershell/test_activate.ps1
```

Experimental harness hooks activate the environment automatically for agent
commands; see `.ai/README.md`. Run the Claude Code hook tests with:

```powershell
& ./scripts/powershell/test_claude_activator.ps1
```

Copy-only installation is intended to avoid global changes; validate its actual
behavior before relying on strict isolation. For isolated graphics diagnostics,
use a dedicated PowerShell invocation with the process-local implicit layer
filter while keeping the explicitly enabled validation layer active:

```powershell
& ./activator.ps1 && ($env:VK_LOADER_LAYERS_DISABLE = '~implicit~') && dotnet run --project src/Tools/Skald.Sandbox -- --frames 1000
```

Warnings about disabled implicit layers are expected. Record the filter in
verification or benchmark results; investigate remaining validation errors.

Regular MSBuild restores use the repository-local `RestorePackagesPath`.
The root `NuGet.Config` clears inherited NuGet fallback package folders.
NuGet's HTTP cache uses the environment's default configuration; SKALD does
not redirect it.

Each .NET tool declares whether installation should pass
`--allow-roll-forward` via `allowRollForward` (default `false`). Leave it
disabled when the package already declares a compatible roll-forward policy.
For example, dotnet-symbol 10.0.750501 uses the legacy
`rollForwardOnNoCandidateFx` setting; the CLI flag adds `rollForward` and
produces an invalid combination on this version. Do not patch installed
runtime configuration files. This option affects new installations only.

Each dependency declares its validation in `deps/config.json` (Vulkan rules
are platform-specific). All paths are relative to that dependency's install
directory. `validation.files` lists required files; `validation.fileTrees`
lists nonempty directories whose recursive file inventory is verified;
`validation.commands` lists optional executable paths and argument arrays.
Executables must also appear in `files`. Commands are started directly, not
through a shell, and must exit with code zero. Use non-mutating probes; they
run even on `--check`, after receipt and file integrity checks. Setup records
SHA-256 hashes of the configured files after installation and successful
probes. If the required file inventory changes, an old receipt may no longer
be valid.

Setup verifies receipts and expected files; it reuses valid installations
and does not replace existing incomplete, corrupt, or unmanaged SDK/tool
directories. If an installation is incomplete, move it aside or remove it as
the owner and rerun setup. Old versions are not automatically removed.
`--check` verifies without downloading or installing; exit codes are 0 (ready), 1 (missing/stale/invalid receipt), or 2 (error). Normal setup returns
0 upon success or 2 on failure. `--root PATH` selects another checkout.

Run isolated setup regression tests after compiling setup (the tests call
the file-based application with no restore):

```sh
dotnet run --file scripts/csharp/setup.cs -- --check
dotnet run --file scripts/csharp/test_setup.cs
```

The tests use isolated file fixtures and a system executable as a validation
probe, not real SDK or tool installation. They
exercise missing and invalid config, receipt verification, non-destructive
failure, idempotence, configured file trees and command failures, and stale
build configuration.

## C# formatting

The repository uses Rider's default C# formatting and member layout as its baseline, with portable overrides in the root `.editorconfig`. The installed .NET 11 CLI supports formatting file-based applications directly:

```sh
dotnet format whitespace scripts/csharp/sync_skills.cs
dotnet format style scripts/csharp/sync_skills.cs --severity info
dotnet format style scripts/csharp/sync_skills.cs --severity info --verify-no-changes
```

For whitespace-only formatting or verification of the entire script directory without MSBuild, use:

```sh
dotnet format whitespace scripts/csharp --folder
dotnet format whitespace scripts/csharp --folder --verify-no-changes
```

Use Rider's Code Cleanup with Apply file layout (or JetBrains CleanupCode when available) for member ordering. The SDK formatter handles Roslyn formatting and style rules, not Rider's member layout. Preserve order-sensitive field initializers and other behavior when rearranging members.
