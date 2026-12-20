using System.Diagnostics;
using System.Text;

// Integration tests use isolated temporary repositories, never the real projections.
var script = Path.GetFullPath("scripts/csharp/sync_skills.cs");

if (!File.Exists(script))
{
    throw new InvalidOperationException("Run from the repository root.");
}

var temp = Path.GetFullPath(Path.GetTempPath());
var root = Path.Combine(temp, $"skald-skill-sync-test-{Guid.NewGuid():N}");
Directory.CreateDirectory(root);

try
{
    Write("AGENTS.md", "Test repository");
    Write(".ai/README.md", "Test harness");
    ExpectExitCode(0, "empty check", "--check");
    Assert(!Directory.Exists(GetPath(".agents")), "Empty check must not write projections.");

    Write(".ai/skills/demo/SKILL.md", "---\nname: demo\ndescription: Test skill\n---\n# Demo\n");
    Write(".ai/skills/demo/references/info.txt", "original\n");
    Write(".claude/skills/unrelated/SKILL.md", "unmanaged");
    ExpectExitCode(1, "missing projections", "--check");
    Assert(!Directory.Exists(GetPath(".agents")), "Drift check must not write projections.");
    ExpectExitCode(0, "initial synchronization");
    AssertEqualFiles(".ai/skills/demo/SKILL.md", ".agents/skills/demo/SKILL.md");
    AssertEqualFiles(".ai/skills/demo/references/info.txt", ".claude/skills/demo/references/info.txt");
    Assert(File.ReadAllText(GetPath(".claude/skills/unrelated/SKILL.md")) == "unmanaged", "Unrelated skill changed.");
    ExpectExitCode(0, "clean check", "--check");
    var manifest = GetPath(".agents/skills/.skald-skill-sync.json");
    var stamp = File.GetLastWriteTimeUtc(manifest);
    ExpectExitCode(0, "idempotent synchronization");
    Assert(File.GetLastWriteTimeUtc(manifest) == stamp, "Idempotent synchronization rewrote manifest.");

    Write(".ai/skills/demo/references/info.txt", "updated\n");
    Write(".ai/skills/demo/added.txt", "new\n");
    ExpectExitCode(1, "canonical update detected", "--check");
    ExpectExitCode(0, "canonical update synchronized");
    AssertEqualFiles(".ai/skills/demo/references/info.txt", ".agents/skills/demo/references/info.txt");

    Write(".claude/skills/demo/references/info.txt", "manual edit\n");
    Write(".ai/skills/demo/references/info.txt", "next\n");
    ExpectExitCode(2, "manual edit conflict");
    Assert(File.ReadAllText(GetPath(".agents/skills/demo/references/info.txt")) == "updated\n", "Preflight did not protect the first target.");
    Assert(File.ReadAllText(GetPath(".claude/skills/demo/references/info.txt")) == "manual edit\n", "Local edit overwritten.");
    Write(".claude/skills/demo/references/info.txt", "updated\n");
    ExpectExitCode(0, "resolved conflict");

    Write(".claude/skills/demo/foreign.txt", "keep me");
    ExpectExitCode(2, "unmanaged file conflict");
    Assert(File.ReadAllText(GetPath(".claude/skills/demo/foreign.txt")) == "keep me", "Unmanaged file overwritten.");
    File.Delete(GetPath(".claude/skills/demo/foreign.txt"));

    File.Delete(GetPath(".agents/skills/demo/added.txt"));
    ExpectExitCode(0, "restore missing managed file");
    AssertEqualFiles(".ai/skills/demo/added.txt", ".agents/skills/demo/added.txt");
    File.Delete(GetPath(".ai/skills/demo/added.txt"));
    ExpectExitCode(0, "remove stale managed file");
    Assert(!File.Exists(GetPath(".agents/skills/demo/added.txt")) && !File.Exists(GetPath(".claude/skills/demo/added.txt")), "Stale file remained.");

    Write(".ai/skills/other/SKILL.md", "---\nname: wrong\ndescription: Invalid\n---\n");
    ExpectExitCode(2, "invalid metadata");
    Write(".ai/skills/other/SKILL.md", "---\nname: other\ndescription: >-\n  Another skill.\n---\n");
    Write(".claude/skills/other/SKILL.md", "unmanaged collision");
    ExpectExitCode(2, "unmanaged package collision");
    Assert(!Directory.Exists(GetPath(".agents/skills/other")), "Collision did not prevent writes to first target.");

    File.Delete(GetPath(".claude/skills/other/SKILL.md"));
    Directory.Delete(GetPath(".claude/skills/other"));
    ExpectExitCode(0, "second package and block metadata");
    File.Delete(GetPath(".ai/skills/other/SKILL.md"));
    Directory.Delete(GetPath(".ai/skills/other"));
    ExpectExitCode(0, "remove obsolete skill package");
    Assert(!Directory.Exists(GetPath(".agents/skills/other")) && !Directory.Exists(GetPath(".claude/skills/other")), "Obsolete package remained.");
    ExpectExitCode(0, "final check", "--check");
    Console.WriteLine("All skill sync integration tests passed.");
    return 0;
}
finally
{
    // Only remove the unique test directory created by this process.
    if (Path.GetDirectoryName(root) == Path.TrimEndingDirectorySeparator(temp) &&
        Path.GetFileName(root).StartsWith("skald-skill-sync-test-", StringComparison.Ordinal))
    {
        Directory.Delete(root, recursive: true);
    }
}

string GetPath(string relative) => Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

void Write(string relative, string value)
{
    var path = GetPath(relative);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, value, new UTF8Encoding(false));
}

static void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}

void AssertEqualFiles(string first, string second) => Assert(File.ReadAllBytes(GetPath(first)).SequenceEqual(File.ReadAllBytes(GetPath(second))), $"File mismatch: {second}");

void ExpectExitCode(int expected, string scenario, params string[] options)
{
    var start = new ProcessStartInfo("dotnet") { UseShellExecute = false };
    foreach (var arg in new[] { "run", "--file", script, "--", "--root", root }.Concat(options))
    {
        start.ArgumentList.Add(arg);
    }

    using var process = Process.Start(start) ?? throw new InvalidOperationException("Could not start dotnet.");
    process.WaitForExit();
    Assert(process.ExitCode == expected, $"{scenario}: expected {expected}, got {process.ExitCode}.");
    Console.WriteLine($"PASS: {scenario}");
}
