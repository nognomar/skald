using System.Diagnostics;
using System.Security.Cryptography;

var setup = Path.GetFullPath("scripts/csharp/setup.cs");
if (!File.Exists(setup))
{
    throw new InvalidOperationException("Run from the repository root.");
}

var temporary = Path.GetFullPath(Path.GetTempPath());
var root = Path.Combine(temporary, $"skald-setup-test-{Guid.NewGuid():N}");
Directory.CreateDirectory(root);

try
{
    File.Copy("global.json", Path.Combine(root, "global.json"));
    const string config = """
        {
            "vulkanSdk": {
                "version": "1.4.370.0",
                "platforms": {
                    "win-x64": {
                        "url": "https://example.invalid/installer.exe",
                        "sha256": "AAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA",
                        "validation": {
                            "files": ["Checks/required.txt", "Checks/where.exe"],
                            "fileTrees": ["Package"],
                            "commands": [{"executable": "Checks/where.exe", "arguments": ["/q", "global.json"]}]
                        }
                    }
                }
            }
        }
        """;
    Write("deps/config.json", config);
    Expect(1, "missing dependencies", "--check");
    Assert(!Directory.Exists(At("deps/.installed")), "Check must not create installation directories.");

    Write("deps/config.json", config.Replace(new string('A', 64), "invalid", StringComparison.Ordinal));
    Expect(2, "invalid hash", "--check");
    Assert(!Directory.Exists(At("deps/.installed")), "Invalid config must not create directories.");
    Write("deps/config.json", config);

    Write("deps/config.json", config.Replace("Checks/required.txt", "../outside.txt", StringComparison.Ordinal));
    Expect(2, "validation path traversal rejected", "--check");
    Write("deps/config.json", config.Replace("\"Checks/where.exe\"],", "\"Checks/other.exe\"],", StringComparison.Ordinal));
    Expect(2, "untracked validation executable rejected", "--check");
    Write("deps/config.json", config);

    const string sdk = "deps/.installed/sdk/vulkan/1.4.370.0";
    string[] files = ["Checks/required.txt", "Checks/where.exe", "Package/nested/data.txt"];
    foreach (var file in files)
    {
        Write($"{sdk}/{file}", "inert test data");
    }
    File.Copy(Path.Combine(Environment.SystemDirectory, "where.exe"), At($"{sdk}/Checks/where.exe"), overwrite: true);
    Expect(2, "unmanaged installation", []);
    Assert(File.ReadAllText(At($"{sdk}/{files[0]}")) == "inert test data", "Unmanaged installation must be preserved.");

    Write($"{sdk}/.skald-install.json", "{\"identity\":\"vulkan:1.4.370.0:" + new string('A', 64) + "\",\"files\":{" +
        string.Join(",", files.Select(file => $"\"{file}\":\"{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(At($"{sdk}/{file}"))))}\"")) + "}}");
    Expect(1, "verified install without build props", "--check");
    Expect(0, "reuse verified SDK and generate props", []);
    Expect(0, "complete check", "--check");
    var props = At("deps/.installed/Vulkan.Sdk.props");
    var previous = File.GetLastWriteTimeUtc(props);
    Assert(File.ReadAllText(props).Contains("sdk/vulkan/1.4.370.0/Bin/glslc.exe", StringComparison.Ordinal), "Unexpected path in props.");
    Expect(0, "idempotent setup", []);
    Assert(previous == File.GetLastWriteTimeUtc(props), "Setup rewrote identical props.");

    Write($"{sdk}/{files[0]}", "corrupted fixture");
    Expect(1, "corruption detected", "--check");
    Expect(2, "corruption is not overwritten", []);
    Assert(File.ReadAllText(At($"{sdk}/{files[0]}")) == "corrupted fixture", "Corrupted installation must be preserved.");

    Write($"{sdk}/{files[0]}", "inert test data");
    File.Delete(At($"{sdk}/{files[2]}"));
    Expect(1, "configured tree must be nonempty", "--check");
    Write($"{sdk}/{files[2]}", "inert test data");
    Write($"{sdk}/Package/extra.txt", "new file");
    Expect(1, "changed tree inventory detected", "--check");
    File.Delete(At($"{sdk}/Package/extra.txt"));

    Write("deps/config.json", config.Replace("\"global.json\"", "\"skald-missing-validation-fixture.txt\"", StringComparison.Ordinal));
    Expect(1, "configured command exit failure", "--check");
    Expect(2, "command failure prevents setup success", []);
    Write("deps/config.json", config);

    Write("deps/config.json", config + "\n");
    Expect(1, "stale build props", "--check");
    Expect(0, "regenerate stale props without reinstall", []);
    Expect(0, "clean final check", "--check");

    var toolConfig = config[..config.LastIndexOf('}')] + """
        , "dotnetTools": {
            "fixture-tool": {
                "version": "1.2.3",
                "allowRollForward": false,
                "validation": {
                    "files": ["payload.dat"],
                    "fileTrees": ["custom-package-layout"]
                }
            }
        }}
        """;
    Write("deps/config.json", toolConfig);
    const string tool = "deps/.installed/tools/dotnet/fixture-tool/1.2.3";
    Write($"{tool}/payload.dat", "tool fixture");
    Write($"{tool}/custom-package-layout/file.txt", "tool package fixture");
    Write($"{tool}/.skald-install.json", "{\"identity\":\"dotnet-tool:fixture-tool:1.2.3\",\"files\":{" +
        string.Join(",", new[] { "payload.dat", "custom-package-layout/file.txt" }.Select(file => $"\"{file}\":\"{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(At($"{tool}/{file}"))))}\"")) + "}}");
    Expect(0, "configured tool layout without hard-coded executable or store", []);
    Expect(0, "configured tool layout check", "--check");
    Write("deps/config.json", toolConfig.Replace("\"allowRollForward\": false", "\"allowRollForward\": \"false\"", StringComparison.Ordinal));
    Expect(2, "invalid roll-forward configuration rejected", "--check");
    Write("deps/config.json", toolConfig);
    Write($"{tool}/custom-package-layout/file.txt", "corrupted tool package fixture");
    Expect(1, "configured tool tree corruption detected", "--check");

    Console.WriteLine("All isolated setup checks passed. No dependency installer or downloaded tool was executed.");
    return 0;
}
finally
{
    if (Path.GetDirectoryName(root) == Path.TrimEndingDirectorySeparator(temporary) && Path.GetFileName(root).StartsWith("skald-setup-test-", StringComparison.Ordinal))
    {
        Directory.Delete(root, recursive: true);
    }
}

string At(string relative) => Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

void Write(string relative, string content)
{
    var path = At(relative);
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    File.WriteAllText(path, content);
}

void Expect(int expected, string scenario, params string[] arguments)
{
    var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet")
    {
        WorkingDirectory = Environment.CurrentDirectory,
        UseShellExecute = false,
        RedirectStandardOutput = true,
        RedirectStandardError = true
    };
    foreach (var arg in new[] { "run", "--no-restore", "--file", setup, "-p:UseSharedCompilation=false", "--", "--root", root }.Concat(arguments))
    {
        start.ArgumentList.Add(arg);
    }
    using var child = Process.Start(start) ?? throw new InvalidOperationException("Cannot start setup.");
    var output = child.StandardOutput.ReadToEndAsync();
    var errors = child.StandardError.ReadToEndAsync();
    child.WaitForExit();
    Assert(child.ExitCode == expected, $"{scenario}: expected {expected}, got {child.ExitCode}\n{output.GetAwaiter().GetResult()}\n{errors.GetAwaiter().GetResult()}");
    Console.WriteLine($"Passed: {scenario}");
}

void Assert(bool condition, string message)
{
    if (!condition)
    {
        throw new InvalidOperationException(message);
    }
}
