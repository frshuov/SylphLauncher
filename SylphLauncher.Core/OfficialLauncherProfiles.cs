using System.Text.Json;
using System.Text.Json.Nodes;

namespace SylphLauncher.Core;

public sealed record OfficialLauncherProfile(
    string Id,
    string Name,
    string Type,
    string? LastVersionId,
    string? GameDirectory,
    string? JavaDirectory,
    string? JavaArguments,
    int? Width,
    int? Height,
    string? Icon,
    DateTimeOffset? Created,
    DateTimeOffset? LastUsed)
{
    public static IReadOnlyList<OfficialLauncherProfile> Read(string directory)
    {
        var path = FindFile(directory);
        if (path == null) return [];
        try
        {
            var root = JsonNode.Parse(File.ReadAllText(path)) as JsonObject;
            if (root?["profiles"] is not JsonObject profiles) return [];
            return profiles.Select(entry => FromJson(entry.Key, entry.Value as JsonObject))
                .Where(profile => profile != null).Cast<OfficialLauncherProfile>().ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    public static void Synchronize(string directory, IEnumerable<OfficialLauncherProfile> profiles,
        IEnumerable<string>? removedIds = null)
    {
        Directory.CreateDirectory(directory);
        var path = FindFile(directory) ?? Path.Combine(directory, "launcher_profiles.json");
        JsonObject root;
        try
        {
            root = JsonNode.Parse(File.Exists(path) ? File.ReadAllText(path) : "{}") as JsonObject ?? [];
        }
        catch (JsonException)
        {
            root = [];
        }

        var target = root["profiles"] as JsonObject ?? [];
        foreach (var id in removedIds ?? [])
            target.Remove(id);
        foreach (var profile in profiles)
            target[profile.Id] = ToJson(profile);
        root["profiles"] = target;
        root["version"] ??= 3;
        var temp = path + ".sylph.tmp";
        File.WriteAllText(temp, root.ToJsonString(new JsonSerializerOptions { WriteIndented = true }));
        File.Move(temp, path, true);
    }

    private static string? FindFile(string directory)
    {
        var modern = Path.Combine(directory, "launcher_profiles_microsoft_store.json");
        var legacy = Path.Combine(directory, "launcher_profiles.json");
        return File.Exists(modern) ? modern : File.Exists(legacy) ? legacy : null;
    }

    private static OfficialLauncherProfile? FromJson(string id, JsonObject? json)
    {
        if (json == null) return null;
        return new OfficialLauncherProfile(
            id,
            json["name"]?.GetValue<string>() ?? id,
            json["type"]?.GetValue<string>() ?? "custom",
            json["lastVersionId"]?.GetValue<string>(),
            json["gameDir"]?.GetValue<string>(),
            json["javaDir"]?.GetValue<string>(),
            json["javaArgs"]?.GetValue<string>(),
            Number(json["resolution"], "width"),
            Number(json["resolution"], "height"),
            json["icon"]?.GetValue<string>(),
            Date(json["created"]),
            Date(json["lastUsed"]));
    }

    private static JsonObject ToJson(OfficialLauncherProfile profile)
    {
        var json = new JsonObject
        {
            ["name"] = profile.Name,
            ["type"] = profile.Type,
            ["lastVersionId"] = profile.LastVersionId,
            ["gameDir"] = profile.GameDirectory,
            ["javaDir"] = profile.JavaDirectory,
            ["javaArgs"] = profile.JavaArguments,
            ["icon"] = profile.Icon,
            ["created"] = profile.Created?.ToString("O"),
            ["lastUsed"] = profile.LastUsed?.ToString("O")
        };
        if (profile.Width is { } || profile.Height is { })
            json["resolution"] = new JsonObject
            {
                ["width"] = profile.Width,
                ["height"] = profile.Height
            };
        foreach (var property in json.Where(p => p.Value == null).Select(p => p.Key).ToArray())
            json.Remove(property);
        return json;
    }

    private static int? Number(JsonNode? parent, string key) =>
        parent is JsonObject obj && obj[key] is JsonValue value && value.TryGetValue<int>(out var number) ? number : null;

    private static DateTimeOffset? Date(JsonNode? value) =>
        value is JsonValue json && DateTimeOffset.TryParse(json.GetValue<string>(), out var date) ? date : null;
}
