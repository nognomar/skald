using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

return await Setup.RunAsync(args);

internal static class Setup
{
    private const string ReceiptName = ".skald-install.json";

    private static readonly HttpClient Client = new()
    {
        Timeout = TimeSpan.FromMinutes(20)
    };

    public static async Task<int> RunAsync(string[] args)
    {
        try
        {
            var check = false;
            string? requestedRoot = null;
            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--check" when !check:
                        check = true;
                        break;
                    case "--root" when requestedRoot is null && i + 1 < args.Length:
                        requestedRoot = args[++i];
                        break;
                    case "--help" or "-h":
                        Console.WriteLine("Usage: dotnet run --file scripts/csharp/setup.cs -- [--check] [--root PATH]");
                        return 0;
                    default:
                        throw new InvalidOperationException($"Unknown or repeated argument: {args[i]}");
                }
            }

            var root = requestedRoot is null ? FindRoot() : Path.GetFullPath(requestedRoot);
            var configPath = LocalPath(root, "deps/config.json");
            using var config = JsonDocument.Parse(await File.ReadAllTextAsync(configPath));
            using var global = JsonDocument.Parse(await File.ReadAllTextAsync(LocalPath(root, "global.json")));
            ValidateDotnet(root, global.RootElement.GetProperty("sdk"));

            if (!OperatingSystem.IsWindows() || RuntimeInformation.OSArchitecture != Architecture.X64)
            {
                throw new PlatformNotSupportedException("This bootstrap currently supports Windows x64 only.");
            }

            var vulkan = config.RootElement.GetProperty("vulkanSdk");
            var version = RequiredString(vulkan, "version");
            var platform = vulkan.GetProperty("platforms").GetProperty("win-x64");
            var uri = new Uri(RequiredString(platform, "url"), UriKind.Absolute);
            var expectedHash = RequiredString(platform, "sha256").ToUpperInvariant();
            if (!Regex.IsMatch(version, @"^\d+\.\d+\.\d+\.\d+$") || uri.Scheme != Uri.UriSchemeHttps || !Regex.IsMatch(expectedHash, "^[0-9A-F]{64}$"))
            {
                throw new InvalidOperationException("Invalid pinned Vulkan SDK version, HTTPS URL or SHA-256.");
            }

            var tools = ReadTools(config.RootElement);
            var sdkValidation = ReadValidation(platform.GetProperty("validation"));
            var sdkIdentity = $"vulkan:{version}:{expectedHash}";
            var sdk = LocalPath(root, $"deps/.installed/sdk/vulkan/{version}");
            var props = LocalPath(root, "deps/.installed/Vulkan.Sdk.props");
            var configHash = HashFile(configPath);
            var propsText = CreateProps(version, configHash);
            if (!check)
            {
                Directory.CreateDirectory(LocalPath(root, "deps/.installed"));
            }

            using var setupLock = check ? null : new FileStream(LocalPath(root, "deps/.installed/setup.lock"), FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
            var ready = CheckInstallation(root, sdk, sdkIdentity, sdkValidation);
            var toolsReady = tools.Select(tool => CheckInstallation(root, ToolPath(root, tool), ToolIdentity(tool), tool.Validation, localEnvironment: true)).ToArray();
            var propsReady = File.Exists(props) && File.ReadAllText(props) == propsText;

            Console.WriteLine($"Vulkan SDK {version}: {(ready ? "verified" : "missing or invalid")}");
            for (var i = 0; i < tools.Length; i++)
            {
                Console.WriteLine($"{tools[i].Name} {tools[i].Version}: {(toolsReady[i] ? "verified" : "missing or invalid")}");
            }

            Console.WriteLine($"Build configuration: {(propsReady ? "up to date" : "missing or stale")}");

            if (check)
            {
                return ready && toolsReady.All(value => value) && propsReady ? 0 : 1;
            }

            if (!ready)
            {
                RequireAbsent(sdk);
                var installer = await ObtainInstallerAsync(root, uri, version, expectedHash);
                Directory.CreateDirectory(Path.GetDirectoryName(sdk)!);
                RunProcess(root, installer, ["--root", sdk, "--accept-licenses", "--default-answer", "--confirm-command", "install", "copy_only=1"]);
                ValidateAndRecord(root, sdk, sdkIdentity, sdkValidation);
            }

            for (var i = 0; i < tools.Length; i++)
            {
                var tool = tools[i];
                var path = ToolPath(root, tool);
                if (toolsReady[i])
                {
                    continue;
                }

                RequireAbsent(path);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                string[] installArguments = ["tool", "install", tool.Name, "--tool-path", path, "--version", tool.Version, "--source", "https://api.nuget.org/v3/index.json"];
                if (tool.AllowRollForward)
                {
                    installArguments = [.. installArguments, "--allow-roll-forward"];
                }

                RunProcess(root, DotnetHost(), installArguments, localEnvironment: true);
                ValidateAndRecord(root, path, ToolIdentity(tool), tool.Validation, localEnvironment: true);
            }

            if (HashFile(configPath) != configHash)
            {
                throw new InvalidOperationException("Dependency config changed during setup. Run setup again.");
            }

            if (!File.Exists(props) || File.ReadAllText(props) != propsText)
            {
                WriteAtomic(props, propsText);
            }

            Console.WriteLine("Setup complete. All configured dependencies verified.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Setup failed: {ex.Message}");
            return 2;
        }
    }

    private static void ValidateDotnet(string root, JsonElement sdk)
    {
        var required = Version.Parse(RequiredString(sdk, "version"));
        if (RequiredString(sdk, "rollForward") != "latestPatch" || sdk.GetProperty("allowPrerelease").GetBoolean())
        {
            throw new InvalidOperationException("Unsupported global.json SDK policy; update setup to match the approved policy.");
        }

        var actualText = RunProcess(root, DotnetHost(), ["--version"], capture: true).Trim();
        if (!Version.TryParse(actualText, out var actual) || actual.Major != required.Major || actual.Minor != required.Minor || actual.Build / 100 != required.Build / 100 || actual < required)
        {
            throw new InvalidOperationException($"Install the SDK selected by global.json ({required}, latestPatch). Found: {actualText}.");
        }

        Console.WriteLine($".NET SDK {actual}: verified");
    }

    private static Tool[] ReadTools(JsonElement config)
    {
        var tools = new List<Tool>();
        if (config.TryGetProperty("dotnetTools", out var entries))
        {
            foreach (var entry in entries.EnumerateObject())
            {
                var version = RequiredString(entry.Value, "version");
                if (!Regex.IsMatch(entry.Name, "^[a-z0-9]+(?:[.-][a-z0-9]+)*$") || !Regex.IsMatch(version, @"^\d+\.\d+\.\d+$") || tools.Any(tool => tool.Name == entry.Name))
                {
                    throw new InvalidOperationException("Invalid or duplicate pinned .NET tool.");
                }

                var allowRollForward = entry.Value.TryGetProperty("allowRollForward", out var rollForward) && rollForward.GetBoolean();
                tools.Add(new Tool(entry.Name, version, allowRollForward, ReadValidation(entry.Value.GetProperty("validation"))));
            }
        }

        return tools.ToArray();
    }

    private static string ToolPath(string root, Tool tool) => LocalPath(root, $"deps/.installed/tools/dotnet/{tool.Name}/{tool.Version}");

    private static string ToolIdentity(Tool tool) => $"dotnet-tool:{tool.Name}:{tool.Version}";

    private static Validation ReadValidation(JsonElement config)
    {
        var files = ReadPaths(config, "files");
        var trees = ReadPaths(config, "fileTrees");
        var commands = new List<ValidationCommand>();
        if (config.TryGetProperty("commands", out var entries))
        {
            foreach (var entry in entries.EnumerateArray())
            {
                var executable = ValidateRelativePath(RequiredString(entry, "executable"));
                if (!files.Contains(executable, StringComparer.Ordinal))
                {
                    throw new InvalidOperationException($"Validation command must also be listed in files: {executable}");
                }

                var arguments = entry.GetProperty("arguments").EnumerateArray().Select(argument => argument.GetString() ?? throw new InvalidOperationException("Null validation argument.")).ToArray();
                commands.Add(new ValidationCommand(executable, arguments));
            }
        }

        if (files.Length == 0 && trees.Length == 0)
        {
            throw new InvalidOperationException("Validation must specify at least one file or file tree.");
        }

        return new Validation(files, trees, commands.ToArray());
    }

    private static string[] ReadPaths(JsonElement config, string property) => config.TryGetProperty(property, out var entries)
        ? entries.EnumerateArray().Select(entry => ValidateRelativePath(entry.GetString() ?? throw new InvalidOperationException($"Null {property} entry."))).ToArray()
        : [];

    private static string ValidateRelativePath(string path)
    {
        if (Path.IsPathRooted(path) || path.Contains('\\') || path.Contains(':') || path.Split('/').Any(part => part is "" or "." or "..") || path.Equals(ReceiptName, StringComparison.OrdinalIgnoreCase))
        {
            throw new InvalidOperationException($"Invalid dependency-relative validation path: {path}");
        }

        return path;
    }

    private static string[]? ResolveFiles(string root, string directory, Validation validation)
    {
        var files = new HashSet<string>(validation.Files, StringComparer.OrdinalIgnoreCase);
        foreach (var tree in validation.FileTrees)
        {
            var path = LocalPath(root, Path.Combine(directory, tree));
            if (!Directory.Exists(path))
            {
                return null;
            }

            var found = false;
            foreach (var file in Directory.EnumerateFiles(path, "*", new EnumerationOptions { RecurseSubdirectories = true, AttributesToSkip = FileAttributes.ReparsePoint }))
            {
                found = true;
                files.Add(Path.GetRelativePath(directory, LocalPath(root, file)).Replace(Path.DirectorySeparatorChar, '/'));
            }

            if (!found)
            {
                return null;
            }
        }

        return files.ToArray();
    }

    private static bool CheckInstallation(string root, string directory, string identity, Validation validation, bool localEnvironment = false)
    {
        if (!File.Exists(LocalPath(root, Path.Combine(directory, ReceiptName))))
        {
            return false;
        }

        var files = ResolveFiles(root, directory, validation);
        if (files is null || !CheckReceipt(root, directory, identity, files))
        {
            return false;
        }

        try
        {
            RunValidationCommands(root, directory, validation, localEnvironment);
            return true;
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            Console.Error.WriteLine($"Validation failed for {directory}: {ex.Message}");
            return false;
        }
    }

    private static void ValidateAndRecord(string root, string directory, string identity, Validation validation, bool localEnvironment = false)
    {
        var files = ResolveFiles(root, directory, validation) ?? throw new InvalidOperationException($"Missing or empty validation file tree in {directory}.");
        RequireFiles(root, directory, files);
        RunValidationCommands(root, directory, validation, localEnvironment);
        WriteReceipt(root, directory, identity, files);
    }

    private static void RunValidationCommands(string root, string directory, Validation validation, bool localEnvironment)
    {
        foreach (var command in validation.Commands)
        {
            RunProcess(root, LocalPath(root, Path.Combine(directory, command.Executable)), command.Arguments, capture: true, localEnvironment: localEnvironment);
        }
    }

    private static bool CheckReceipt(string root, string directory, string identity, string[] files)
    {
        var receipt = LocalPath(root, Path.Combine(directory, ReceiptName));
        if (!File.Exists(receipt))
        {
            return false;
        }

        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(receipt));
            if (RequiredString(doc.RootElement, "identity") != identity)
            {
                return false;
            }

            var hashes = doc.RootElement.GetProperty("files");
            if (hashes.EnumerateObject().Count() != files.Length)
            {
                return false;
            }

            foreach (var file in files)
            {
                var path = LocalPath(root, Path.Combine(directory, file));
                if (!File.Exists(path) || !hashes.TryGetProperty(file, out var hash) || HashFile(path) != hash.GetString())
                {
                    return false;
                }
            }

            return true;
        }
        catch (JsonException)
        {
            return false;
        }
    }

    private static void RequireFiles(string root, string directory, string[] files)
    {
        foreach (var file in files)
        {
            if (!File.Exists(LocalPath(root, Path.Combine(directory, file))))
            {
                throw new InvalidOperationException($"Installation is missing {file} in {directory}.");
            }
        }
    }

    private static void WriteReceipt(string root, string directory, string identity, string[] files)
    {
        RequireFiles(root, directory, files);
        var hashes = files.ToDictionary(file => file, file => HashFile(LocalPath(root, Path.Combine(directory, file))));
        using var output = new MemoryStream();
        using (var writer = new Utf8JsonWriter(output, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();
            writer.WriteString("identity", identity);
            writer.WriteStartObject("files");
            foreach (var entry in hashes.OrderBy(entry => entry.Key, StringComparer.Ordinal))
            {
                writer.WriteString(entry.Key, entry.Value);
            }

            writer.WriteEndObject();
            writer.WriteEndObject();
        }

        WriteAtomic(LocalPath(root, Path.Combine(directory, ReceiptName)), Encoding.UTF8.GetString(output.ToArray()) + "\n");
    }

    private static void RequireAbsent(string path)
    {
        if (Path.Exists(path))
        {
            throw new InvalidOperationException($"An incomplete, modified or unmanaged installation exists at {path}. Move it aside or remove it yourself, then rerun setup. Existing files were preserved.");
        }
    }

    private static async Task<string> ObtainInstallerAsync(string root, Uri uri, string version, string expectedHash)
    {
        var name = $"vulkansdk-windows-X64-{version}.exe";
        var distribution = LocalPath(root, $"deps/distr/{name}");
        if (File.Exists(distribution))
        {
            if (HashFile(distribution) != expectedHash)
            {
                throw new InvalidOperationException($"Bundled installer failed SHA-256 verification: {distribution}");
            }

            return distribution;
        }

        var cached = LocalPath(root, $"deps/.installed/cache/{name}");
        if (File.Exists(cached) && HashFile(cached) == expectedHash)
        {
            return cached;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(cached)!);
        var temporary = cached + "." + Guid.NewGuid().ToString("N") + ".partial";
        try
        {
            Console.WriteLine($"Downloading Vulkan SDK {version}...");
            using var response = await Client.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await using (var output = new FileStream(temporary, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                await response.Content.CopyToAsync(output);
            }

            if (HashFile(temporary) != expectedHash)
            {
                throw new InvalidOperationException("Downloaded Vulkan installer failed SHA-256 verification.");
            }

            File.Move(temporary, cached, overwrite: true);
            return cached;
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private static string CreateProps(string version, string hash) =>
        "<Project>\n" +
        "    <PropertyGroup>\n" +
        $"        <SkaldDependencyConfigHash>{hash}</SkaldDependencyConfigHash>\n" +
        $"        <GlslcPath>$(MSBuildThisFileDirectory)sdk/vulkan/{version}/Bin/glslc.exe</GlslcPath>\n" +
        "    </PropertyGroup>\n" +
        "</Project>\n";

    private static string RunProcess(string root, string executable, string[] arguments, bool capture = false, bool localEnvironment = false)
    {
        var start = new ProcessStartInfo(executable) { WorkingDirectory = root, UseShellExecute = false, RedirectStandardOutput = capture };
        foreach (var argument in arguments)
        {
            start.ArgumentList.Add(argument);
        }

        if (localEnvironment)
        {
            start.Environment["NUGET_PACKAGES"] = LocalPath(root, "deps/.installed/nuget/packages");
            start.Environment["DOTNET_CLI_HOME"] = LocalPath(root, "deps/.installed/tools/dotnet-home");
            start.Environment["DOTNET_ADD_GLOBAL_TOOLS_TO_PATH"] = "0";
        }

        using var process = Process.Start(start) ?? throw new InvalidOperationException($"Cannot start {executable}.");
        var output = capture ? process.StandardOutput.ReadToEnd() : "";
        process.WaitForExit();
        if (process.ExitCode != 0)
        {
            throw new InvalidOperationException($"{executable} exited with code {process.ExitCode}.");
        }

        return output;
    }

    private static string DotnetHost() => Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet";

    private static string FindRoot()
    {
        for (var directory = new DirectoryInfo(Environment.CurrentDirectory); directory is not null; directory = directory.Parent)
        {
            if (File.Exists(Path.Combine(directory.FullName, "deps/config.json")) && File.Exists(Path.Combine(directory.FullName, "global.json")))
            {
                return directory.FullName;
            }
        }

        throw new InvalidOperationException("Run setup from the SKALD checkout.");
    }

    private static string LocalPath(string root, string path)
    {
        var full = Path.GetFullPath(path, root);
        var relative = Path.GetRelativePath(root, full);
        if (relative == ".." || relative.StartsWith(".." + Path.DirectorySeparatorChar, StringComparison.Ordinal) || Path.IsPathRooted(relative))
        {
            throw new InvalidOperationException($"Path escapes repository: {path}");
        }

        var current = root;
        foreach (var part in relative.Split(Path.DirectorySeparatorChar))
        {
            current = Path.Combine(current, part);
            if (Path.Exists(current) && (File.GetAttributes(current) & FileAttributes.ReparsePoint) != 0)
            {
                throw new InvalidOperationException($"Refusing reparse point: {current}");
            }
        }

        return full;
    }

    private static string HashFile(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static string RequiredString(JsonElement element, string name) => element.GetProperty(name).GetString() ?? throw new InvalidOperationException($"Missing {name}.");

    private static void WriteAtomic(string path, string content)
    {
        var temporary = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temporary, content);
            File.Move(temporary, path, overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }
    }

    private sealed record Tool(string Name, string Version, bool AllowRollForward, Validation Validation);

    private sealed record Validation(string[] Files, string[] FileTrees, ValidationCommand[] Commands);

    private sealed record ValidationCommand(string Executable, string[] Arguments);
}
