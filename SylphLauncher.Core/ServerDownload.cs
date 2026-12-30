using System.Net.Http.Json;

namespace SylphLauncher.Core;

public static class ServerDownload
{
    private static readonly HttpClient Http = new();
    private sealed record Manifest(Entry[] Versions);
    private sealed record Entry(string Id, Uri Url);
    private sealed record VersionInfo(Downloads Downloads);
    private sealed record Downloads(Artifact? Server);
    private sealed record Artifact(Uri Url, string Sha1, long Size);

    public static async Task DownloadAsync(string version, string destination, CancellationToken token,
        DownloadSource source = DownloadSource.Official)
    {
        const string manifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
        var manifest = await Http.GetFromJsonAsync<Manifest>(manifestUrl, token);
        var entry = manifest?.Versions.FirstOrDefault(v => v.Id == version)
            ?? throw new LauncherException(LauncherError.UnofficialVersion);
        var info = await Http.GetFromJsonAsync<VersionInfo>(entry.Url, token);
        var server = info?.Downloads.Server ?? throw new LauncherException(LauncherError.ServerUnavailable);
        await new FileDownloader(Http, source).DownloadAsync(
            server.Url, destination, server.Sha1, server.Size, null, token);
    }
}
