using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;

return SkillSync.Run(args);

internal static class SkillSync
{
    private const string ManifestName = ".skald-skill-sync.json";
    private static readonly string[] Targets = [".agents/skills", ".claude/skills"];
    private static readonly UTF8Encoding Utf8 = new(false, true);
    private static readonly Regex SkillName = new(@"^[a-z0-9]+(?:-[a-z0-9]+)*$", RegexOptions.CultureInvariant);

    public static int Run(string[] args)
    {
        try
        {
            var check = false;
            string? root = null;

            for (var i = 0; i < args.Length; i++)
            {
                switch (args[i])
                {
                    case "--check" when !check:
                        check = true;
                        break;
                    case "--root" when root is null && i + 1 < args.Length:
                        root = args[++i];
                        break;
                    case "--help" or "-h":
                        Console.WriteLine("Usage: dotnet run --file scripts/csharp/sync_skills.cs -- [--check] [--root PATH]");
                        return 0;
                    default:
                        throw new InvalidOperationException($"Unknown or repeated argument: {args[i]}");
                }
            }

            root = root is null ? FindRoot() : Path.GetFullPath(root);
            if (!IsRoot(root))
            {
                throw new InvalidOperationException($"Not a SKALD repository root: {root}");
            }

            EnsureSafePath(root, ".ai/skills");
            var source = PathFor(root, ".ai/skills");
            var desired = ReadSources(source);

            // Preflight every target before modifying any of them.
            var plans = Targets.Select(target => Plan(root, target, desired, Directory.Exists(source))).ToArray();
            var drift = plans.Any(plan => plan.HasChanges);

            foreach (var plan in plans)
            {
                Console.WriteLine(
                    $"{plan.Target}: {plan.Writes.Count} to copy, {plan.Deletes.Count} to remove{(plan.UpdateManifest ? ", manifest update" : "")}");
            }

            if (check)
            {
                Console.WriteLine(drift ? "Skill projections are out of sync." : "Skill projections are up to date.");
                return drift ? 1 : 0;
            }

            foreach (var plan in plans)
            {
                Apply(root, source, plan, desired);
            }

            if (Targets.Any(target => Plan(root, target, desired, Directory.Exists(source)).HasChanges))
            {
                throw new InvalidOperationException("Post-sync verification failed.");
            }

            Console.WriteLine(drift ? "Skill projections synchronized and verified." : "Skill projections are up to date.");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine($"Skill sync failed: {ex.Message}");
            return 2;
        }
    }

    private static SyncPlan Plan(string root, string target, SortedDictionary<string, string> desired, bool sourceExists)
    {
        EnsureSafePath(root, target);
        var dest = PathFor(root, target);

        if (Path.Exists(dest) && !Directory.Exists(dest))
        {
            throw new InvalidOperationException($"Not a directory: {dest}");
        }

        var manifest = Path.Combine(dest, ManifestName);
        var previous = NewMap();
        string? rawManifest = null;

        if (Path.Exists(manifest))
        {
            RejectLink(manifest);
            rawManifest = File.ReadAllText(manifest, Utf8);
            using var doc = JsonDocument.Parse(rawManifest);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (var property in doc.RootElement.EnumerateObject())
            {
                ValidateKey(property.Name);
                var hash = property.Value.GetString();

                if (!seen.Add(property.Name) || hash is null || !Regex.IsMatch(hash, "^[0-9A-F]{64}$"))
                {
                    throw new InvalidOperationException($"Invalid manifest entry: {property.Name}");
                }

                previous.Add(property.Name, hash);
            }
        }
        if (!sourceExists && previous.Count != 0)
        {
            throw new InvalidOperationException("Canonical skills directory is missing; refusing to remove managed skills.");
        }

        var oldPackages = previous.Keys.Select(Package).ToHashSet(StringComparer.Ordinal);
        var packages = oldPackages.Union(desired.Keys.Select(Package), StringComparer.Ordinal).ToHashSet(StringComparer.Ordinal);
        var actual = NewMap();

        if (Directory.Exists(dest))
        {
            var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var wanted = packages.ToHashSet(StringComparer.OrdinalIgnoreCase);

            foreach (var entry in Directory.EnumerateFileSystemEntries(dest))
            {
                var name = Path.GetFileName(entry);

                if (!wanted.Contains(name))
                {
                    // Unmanaged skills belong to their owner.
                    continue;
                }

                if (!packages.Contains(name) || !oldPackages.Contains(name) || !Directory.Exists(entry))
                {
                    throw new InvalidOperationException($"Unmanaged skill or path collision: {entry}");
                }

                if (!paths.Add(name))
                {
                    throw new InvalidOperationException($"Case-insensitive path collision: {entry}");
                }

                ReadTree(dest, entry, actual, paths);
            }
        }

        foreach (var (key, hash) in actual)
        {
            if (!previous.TryGetValue(key, out var oldHash))
            {
                throw new InvalidOperationException($"Unmanaged file in generated skill: {target}/{key}");
            }

            if (hash != oldHash && (!desired.TryGetValue(key, out var newHash) || hash != newHash))
            {
                throw new InvalidOperationException($"Locally modified generated file: {target}/{key}");
            }
        }

        var writes = desired.Keys.Where(key => !actual.TryGetValue(key, out var hash) || hash != desired[key]).ToList();
        var deletes = actual.Keys.Where(key => !desired.ContainsKey(key)).ToList();

        // Refuse file/directory and case-only renames instead of risking clobbering paths.
        foreach (var key in writes)
        {
            var path = PathFor(dest, key);

            if (Directory.Exists(path))
            {
                throw new InvalidOperationException($"Directory conflicts with file: {path}");
            }

            for (var parent = Path.GetDirectoryName(path); parent is not null && parent != dest; parent = Path.GetDirectoryName(parent))
            {
                if (File.Exists(parent))
                {
                    throw new InvalidOperationException($"File conflicts with directory: {parent}");
                }
            }

            if (actual.Keys.Any(old => old != key && string.Equals(old, key, StringComparison.OrdinalIgnoreCase)))
            {
                throw new InvalidOperationException($"Case-only rename requires manual resolution: {target}/{key}");
            }
        }

        var updateManifest = rawManifest is not null || desired.Count != 0;
        updateManifest = updateManifest && rawManifest != Serialize(desired);
        return new SyncPlan(target, writes, deletes, updateManifest);
    }

    private static void Apply(string root, string source, SyncPlan plan, SortedDictionary<string, string> desired)
    {
        var dest = PathFor(root, plan.Target);

        foreach (var key in plan.Writes)
        {
            EnsureSafePath(root, $"{plan.Target}/{key}");
            var path = PathFor(dest, key);
            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.Copy(PathFor(source, key), path, overwrite: true);
        }

        foreach (var key in plan.Deletes)
        {
            EnsureSafePath(root, $"{plan.Target}/{key}");
            var path = PathFor(dest, key);
            File.Delete(path);

            for (var parent = Path.GetDirectoryName(path); parent is not null && parent != dest && Directory.Exists(parent); parent = Path.GetDirectoryName(parent))
            {
                if (Directory.EnumerateFileSystemEntries(parent).Any())
                {
                    break;
                }

                Directory.Delete(parent); // Empty directories only; never recursive.
            }
        }

        if (plan.UpdateManifest)
        {
            Directory.CreateDirectory(dest);
            EnsureSafePath(root, $"{plan.Target}/{ManifestName}");
            File.WriteAllText(Path.Combine(dest, ManifestName), Serialize(desired), Utf8);
        }
    }

    private static string FindRoot()
    {
        for (DirectoryInfo? dir = new(Environment.CurrentDirectory); dir is not null; dir = dir.Parent)
        {
            if (IsRoot(dir.FullName))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Run from the SKALD repository or pass --root PATH.");
    }

    private static SortedDictionary<string, string> ReadSources(string source)
    {
        var result = NewMap();

        if (!Path.Exists(source))
        {
            return result;
        }

        if (!Directory.Exists(source))
        {
            throw new InvalidOperationException($"Not a directory: {source}");
        }

        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var dir in Directory.EnumerateFileSystemEntries(source).Order(StringComparer.Ordinal))
        {
            RejectLink(dir);
            if (!Directory.Exists(dir))
            {
                throw new InvalidOperationException($"Expected a skill directory: {dir}");
            }

            var name = Path.GetFileName(dir);
            ValidateName(name);

            if (!paths.Add(name))
            {
                throw new InvalidOperationException($"Duplicate skill: {name}");
            }

            ReadTree(source, dir, result, paths);

            if (!result.ContainsKey($"{name}/SKILL.md"))
            {
                throw new InvalidOperationException($"Missing {name}/SKILL.md");
            }

            ValidateMetadata(Path.Combine(dir, "SKILL.md"), name);
        }

        return result;
    }

    private static void ReadTree(string basePath, string dir, SortedDictionary<string, string> files, HashSet<string> paths)
    {
        RejectLink(dir);

        foreach (var path in Directory.EnumerateFileSystemEntries(dir).Order(StringComparer.Ordinal))
        {
            RejectLink(path);
            var key = Relative(basePath, path);
            ValidateKey(key);

            if (!paths.Add(key))
            {
                throw new InvalidOperationException($"Case-insensitive path collision: {key}");
            }

            if (Directory.Exists(path))
            {
                ReadTree(basePath, path, files, paths);
            }
            else
            {
                files.Add(key, Hash(path));
            }
        }
    }

    // Deliberately support only the documented, dependency-free YAML subset.
    private static void ValidateMetadata(string path, string expectedName)
    {
        var lines = File.ReadAllLines(path, Utf8);

        if (lines.Length == 0 || lines[0] != "---")
        {
            throw new InvalidOperationException($"Missing YAML front matter: {path}");
        }

        var end = Array.IndexOf(lines, "---", 1);

        if (end < 0)
        {
            throw new InvalidOperationException($"Unclosed YAML front matter: {path}");
        }

        var values = new Dictionary<string, string>(StringComparer.Ordinal);

        for (var i = 1; i < end; i++)
        {
            var line = lines[i];

            if (string.IsNullOrWhiteSpace(line) || line.StartsWith('#'))
            {
                continue;
            }

            var colon = line.IndexOf(':');

            if (colon < 1)
            {
                throw new InvalidOperationException($"Invalid metadata line in {path}: {line}");
            }

            var key = line[..colon];

            if (key is not ("name" or "description") || values.ContainsKey(key))
            {
                throw new InvalidOperationException($"Unsupported or duplicate metadata key in {path}: {key}");
            }

            var value = line[(colon + 1)..].Trim();

            if (key == "description" && value is "|" or "|-" or "|+" or ">" or ">-" or ">+")
            {
                var block = new List<string>();

                while (i + 1 < end && (lines[i + 1].StartsWith(' ') || string.IsNullOrWhiteSpace(lines[i + 1])))
                {
                    block.Add(lines[++i].Trim());
                }

                value = string.Join(' ', block).Trim();
            }
            else if (value.StartsWith('"'))
            {
                using var quoted = JsonDocument.Parse(value);
                value = quoted.RootElement.GetString() ?? "";
            }
            else if (value.StartsWith('\'') && value.EndsWith('\'') && value.Length >= 2)
            {
                var inner = value[1..^1];

                if (inner.Replace("''", "").Contains('\''))
                {
                    throw new InvalidOperationException($"Invalid quoted metadata in {path}");
                }

                value = inner.Replace("''", "'");
            }
            else if (value.Length == 0 || value.StartsWith('\'') || "!&*{}[]|>@`#%?".Contains(value[0]) ||
                     value.Contains(": ") || value.Contains(" #") || value.Contains('\t'))
            {
                throw new InvalidOperationException($"Use a quoted scalar or an indented description block in {path}");
            }

            values.Add(key, value);
        }
        if (!values.TryGetValue("name", out var name) || name != expectedName ||
            !values.TryGetValue("description", out var description) || string.IsNullOrWhiteSpace(description) || description.Length > 1024)
        {
            throw new InvalidOperationException($"SKILL.md requires name '{expectedName}' and a nonempty description (max 1024 characters): {path}");
        }
    }

    private static void ValidateName(string name)
    {
        if (name.Length is < 1 or > 64 || !SkillName.IsMatch(name))
        {
            throw new InvalidOperationException($"Invalid skill name: {name}");
        }
    }

    private static void ValidateKey(string key)
    {
        var parts = key.Split('/');
        if (parts.Length < 2)
        {
            throw new InvalidOperationException($"Invalid skill file path: {key}");
        }

        ValidateName(parts[0]);

        foreach (var part in parts)
        {
            if (part.Length == 0 || part is "." or ".." || part.EndsWith('.') || part.EndsWith(' ') ||
                part.Any(c => c < 32 || "<>:\"\\|?*".Contains(c)))
            {
                throw new InvalidOperationException($"Invalid or non-portable skill file path: {key}");
            }
        }
    }

    // Check every existing component before reading or writing a path in the repository.
    private static void EnsureSafePath(string root, string relative)
    {
        RejectLink(root);
        var path = root;

        foreach (var part in relative.Split('/'))
        {
            path = Path.Combine(path, part);
            if (!Path.Exists(path))
            {
                break;
            }

            RejectLink(path);
        }
    }

    private static void RejectLink(string path)
    {
        if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
        {
            throw new InvalidOperationException($"Links and reparse points are not supported: {path}");
        }
    }

    private static string Serialize(SortedDictionary<string, string> map)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, new JsonWriterOptions { Indented = true }))
        {
            writer.WriteStartObject();

            foreach (var (key, hash) in map)
            {
                writer.WriteString(key, hash);
            }

            writer.WriteEndObject();
        }

        return Utf8.GetString(stream.ToArray()).Replace("\r\n", "\n") + "\n";
    }

    private static string Hash(string path)
    {
        using var stream = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(stream));
    }

    private static bool IsRoot(string path) => File.Exists(PathFor(path, "AGENTS.md")) && File.Exists(PathFor(path, ".ai/README.md"));

    private static SortedDictionary<string, string> NewMap() => new(StringComparer.Ordinal);

    private static string PathFor(string root, string relative) => Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar));

    private static string Relative(string root, string path) => Path.GetRelativePath(root, path).Replace(Path.DirectorySeparatorChar, '/');

    private static string Package(string key) => key[..key.IndexOf('/')];

    private sealed record SyncPlan(string Target, List<string> Writes, List<string> Deletes, bool UpdateManifest)
    {
        public bool HasChanges => Writes.Count != 0 || Deletes.Count != 0 || UpdateManifest;
    }
}
