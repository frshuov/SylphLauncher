using System.Text.Json;
using CmlLib.Core.ProcessBuilder;

namespace SylphLauncher.Core;

public sealed record QuickPlay(string Type, string Id, string Name)
{
    public static QuickPlay? ReadLog(string path)
    {
        if (!File.Exists(path))
            return null;

        using var stream = File.OpenRead(path);
        if (stream.Length > 65536)
            throw new LauncherException(LauncherError.QuickPlayLogTooLarge);
        var entries = JsonSerializer.Deserialize<QuickPlay[]>(stream, JsonSerializerOptions.Web);
        var world = entries?.FirstOrDefault();
        return world != null && world.IsValid() ? world : null;
    }

    public bool IsValid()
    {
        if (string.IsNullOrWhiteSpace(Id) || Id.Any(char.IsControl) || Id.Contains('"') || string.IsNullOrWhiteSpace(Name))
            return false;
        return Type switch
        {
            "singleplayer" => Id is not "." and not ".." && !Id.Contains('/') && !Id.Contains('\\')
                && Id.IndexOfAny(Path.GetInvalidFileNameChars()) < 0,
            "multiplayer" => Address() != null,
            "realms" => long.TryParse(Id, out var realm) && realm > 0,
            _ => false
        };
    }

    private Uri? Address()
    {
        if (!Uri.TryCreate($"minecraft://{Id}", UriKind.Absolute, out var uri) ||
            uri.UserInfo.Length > 0 || uri.PathAndQuery != "/" || uri.Fragment.Length > 0 ||
            uri.HostNameType == UriHostNameType.Unknown || uri.Port == 0)
            return null;
        return uri;
    }

    internal void Apply(MLaunchOption options)
    {
        if (!IsValid())
            throw new LauncherException(LauncherError.InvalidQuickPlayTarget);
        options.ServerIp = null;
        switch (Type)
        {
            case "singleplayer":
                options.QuickPlaySingleplayer = Id;
                break;
            case "realms":
                options.QuickPlayRealms = Id;
                break;
            case "multiplayer":
                var uri = Address()!;
                options.ServerIp = uri.Host;
                options.ServerPort = uri.IsDefaultPort ? 25565 : uri.Port;
                break;
        }
    }
}
