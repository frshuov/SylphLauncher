using System.Text.Json;

namespace SylphLauncher.Core;

public sealed class VersionArchive(string gameDirectory)
{
    private readonly string _versions = Path.Combine(gameDirectory, "versions");
    private readonly string _archive = Path.Combine(gameDirectory, "archived-versions");

    public string[] List() => VersionsIn(_archive).Order().ToArray();

    public void Archive(string id)
    {
        var installed = VersionsIn(_versions).ToArray();
        if (!installed.Contains(id))
            throw new LauncherException(LauncherError.InvalidVersion);

        foreach (var version in installed.Where(v => v != id))
        {
            using var file = File.OpenRead(Path.Combine(_versions, version, version + ".json"));
            using var json = JsonDocument.Parse(file);
            if (References(json.RootElement, "inheritsFrom", id) || References(json.RootElement, "jar", id))
                throw new LauncherException(LauncherError.VersionInUse);
        }

        Directory.CreateDirectory(_archive);
        Directory.Move(Path.Combine(_versions, id), Path.Combine(_archive, id));
    }

    public void Restore(string id)
    {
        if (!VersionsIn(_archive).Contains(id))
            throw new LauncherException(LauncherError.InvalidVersion);
        Directory.CreateDirectory(_versions);
        Directory.Move(Path.Combine(_archive, id), Path.Combine(_versions, id));
    }

    private static bool References(JsonElement version, string key, string id) =>
        version.TryGetProperty(key, out var value) && value.ValueKind == JsonValueKind.String &&
        string.Equals(value.GetString(), id, StringComparison.OrdinalIgnoreCase);

    private static IEnumerable<string> VersionsIn(string directory)
    {
        if (!Directory.Exists(directory)) yield break;
        foreach (var path in Directory.EnumerateDirectories(directory))
        {
            var name = Path.GetFileName(path);
            if (File.Exists(Path.Combine(path, name + ".json")))
                yield return name;
        }
    }
}
