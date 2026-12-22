# Script Instructions

- Store repository automation under `scripts/<language>/`. Prefer C# file-based applications on the installed .NET SDK.
- Name script files using lowercase `snake_case` across languages (for example, `sync_skills.cs`, `run_tests.ps1`, `run_tests.bat`). This is a file naming convention, not a change to normal language-specific identifier conventions.
- Name a script's test file by prefixing the original script filename with `test_`, preserving its basename (for example, `sync_skills.cs` → `test_sync_skills.cs`).
- Keep command examples, documentation, and test invocations consistent with script filenames.
- Keep tests for repository automation alongside the scripts they exercise. Place engine and gameplay regression tests in test projects outside `scripts/`.
