using System.Security.Cryptography;
using System.Threading.Tasks.Dataflow;
using CmlLib.Core;
using CmlLib.Core.Files;
using CmlLib.Core.Installers;

namespace SylphLauncher.Core;

public enum DownloadSource
{
    Official,
    BmclApi
}

internal sealed class GameInstaller(HttpClient client, DownloadSource source, int parallelDownloads)
    : ParallelGameInstaller(4, parallelDownloads, DataflowBlockOptions.Unbounded, client)
{
    private readonly FileDownloader _downloader = new(client, source);

    protected override Task Download(GameFile file, IProgress<ByteProgress>? progress, CancellationToken token) =>
        _downloader.DownloadAsync(new Uri(file.Url!), file.Path!, file.Hash, file.Size, progress, token);
}

internal sealed class FileDownloader(HttpClient client, DownloadSource source)
{
    private int _mirrorFailures;

    internal static Uri? MirrorFor(Uri url)
    {
        if (url.Scheme != Uri.UriSchemeHttps || !url.IsDefaultPort || url.UserInfo.Length > 0 ||
            url.Query.Length > 0 || url.Fragment.Length > 0)
            return null;

        var prefix = url.Host switch
        {
            "resources.download.minecraft.net" => "/assets",
            "libraries.minecraft.net" or "maven.fabricmc.net" or "maven.minecraftforge.net" => "/maven",
            "piston-data.mojang.com" or "launcher.mojang.com" when url.AbsolutePath.StartsWith("/v1/objects/") => "",
            _ => null
        };
        return prefix == null ? null : new Uri("https://bmclapi2.bangbang93.com" + prefix + url.AbsolutePath);
    }

    internal async Task DownloadAsync(Uri origin, string path, string? sha1, long size,
        IProgress<ByteProgress>? progress, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temp = path + $".{Guid.NewGuid():N}.part";
        try
        {
            var mirror = source == DownloadSource.BmclApi && sha1 is { Length: 40 } && Volatile.Read(ref _mirrorFailures) < 3
                ? MirrorFor(origin) : null;
            if (mirror == null || !await TryMirrorAsync(mirror, temp, sha1!, size, progress, token))
                await FetchAsync(origin, temp, sha1, size, progress, token);
            token.ThrowIfCancellationRequested();
            File.Move(temp, path, true);
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private async Task<bool> TryMirrorAsync(Uri mirror, string temp, string sha1, long size,
        IProgress<ByteProgress>? progress, CancellationToken token)
    {
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
            timeout.CancelAfter(TimeSpan.FromSeconds(size > 1024 * 1024 ? 90 : 12));
            await FetchAsync(mirror, temp, sha1, size, progress, timeout.Token);
            Interlocked.Exchange(ref _mirrorFailures, 0);
            return true;
        }
        catch (Exception ex) when (!token.IsCancellationRequested &&
            ex is HttpRequestException or IOException or OperationCanceledException or LauncherException)
        {
            Interlocked.Increment(ref _mirrorFailures);
            return false;
        }
    }

    private async Task FetchAsync(Uri url, string temp, string? sha1, long size,
        IProgress<ByteProgress>? progress, CancellationToken token)
    {
        using var response = await client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
        response.EnsureSuccessStatusCode();
        var total = size > 0 ? size : response.Content.Headers.ContentLength ?? 0;
        await using var input = await response.Content.ReadAsStreamAsync(token);
        await using var output = new FileStream(temp, FileMode.Create, FileAccess.Write, FileShare.None);
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA1);
        var buffer = new byte[65536];
        int count;
        while ((count = await input.ReadAsync(buffer, token)) > 0)
        {
            if (size > 0 && output.Position + count > size)
                throw new LauncherException(LauncherError.DownloadChecksumMismatch);
            hash.AppendData(buffer, 0, count);
            await output.WriteAsync(buffer.AsMemory(0, count), token);
            progress?.Report(new ByteProgress(total, output.Position));
        }

        if ((size > 0 && size != output.Position) || (!string.IsNullOrEmpty(sha1) &&
            !Convert.ToHexString(hash.GetHashAndReset()).Equals(sha1, StringComparison.OrdinalIgnoreCase)))
            throw new LauncherException(LauncherError.DownloadChecksumMismatch);
    }
}
