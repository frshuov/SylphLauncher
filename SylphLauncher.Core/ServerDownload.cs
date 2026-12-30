using System.Net.Http.Json;
using System.Security.Cryptography;

namespace SylphLauncher.Core;

public static class ServerDownload
{
    private static readonly HttpClient Http = new();
    private sealed record Manifest(Entry[] Versions);
    private sealed record Entry(string Id, Uri Url);
    private sealed record VersionInfo(Downloads Downloads);
    private sealed record Downloads(Artifact? Server);
    private sealed record Artifact(Uri Url, string Sha1);

    public static async Task DownloadAsync(string version, string destination, CancellationToken token)
    {
        const string manifestUrl = "https://piston-meta.mojang.com/mc/game/version_manifest_v2.json";
        var manifest = await Http.GetFromJsonAsync<Manifest>(manifestUrl, token);
        var entry = manifest?.Versions.FirstOrDefault(v => v.Id == version)
            ?? throw new LauncherException(LauncherError.UnofficialVersion);
        var info = await Http.GetFromJsonAsync<VersionInfo>(entry.Url, token);
        var server = info?.Downloads.Server ?? throw new LauncherException(LauncherError.ServerUnavailable);
        var temp = destination + $".{Guid.NewGuid():N}.part";
        try
        {
            await using (var file = new FileStream(temp, FileMode.CreateNew, FileAccess.ReadWrite, FileShare.None))
            {
                using var response = await Http.GetAsync(server.Url, HttpCompletionOption.ResponseHeadersRead, token);
                response.EnsureSuccessStatusCode();
                await response.Content.CopyToAsync(file, token);
                file.Position = 0;
                var hash = await SHA1.HashDataAsync(file, token);
                if (!hash.AsSpan().SequenceEqual(Convert.FromHexString(server.Sha1)))
                    throw new LauncherException(LauncherError.ServerChecksumMismatch);
            }
            File.Move(temp, destination, true);
        }
        finally
        {
            File.Delete(temp);
        }
    }
}
