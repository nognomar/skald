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
