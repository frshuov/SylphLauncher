using System.IO.Compression;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json;

namespace SylphLauncher.Core;

public sealed record ModrinthPackManifest(
    string Name,
    string MinecraftVersion,
    LoaderType? Loader,
    string? LoaderVersion);

public sealed class ModrinthPackImporter(HttpClient? http = null)
{
    private readonly HttpClient _http = http ?? new HttpClient();

    public async Task<ModrinthPackManifest> InstallAsync(string archive, string destination,
        IProgress<double>? progress, CancellationToken token)
    {
        using var zip = ZipFile.OpenRead(archive);
        var index = zip.GetEntry("modrinth.index.json")
            ?? throw new InvalidDataException("这不是有效的 Modrinth 整合包。");
        using var indexStream = index.Open();
        using var document = await JsonDocument.ParseAsync(indexStream, cancellationToken: token);
        var root = document.RootElement;
        if (!root.TryGetProperty("dependencies", out var dependencies) ||
            !dependencies.TryGetProperty("minecraft", out var minecraft) ||
            string.IsNullOrWhiteSpace(minecraft.GetString()))
            throw new InvalidDataException("整合包没有声明 Minecraft 版本。");

        Directory.CreateDirectory(destination);
        var files = root.TryGetProperty("files", out var filesElement)
            ? filesElement.EnumerateArray().ToArray() : [];
        var completed = 0;
        foreach (var file in files)
        {
            token.ThrowIfCancellationRequested();
            var relative = SafeRelative(file.GetProperty("path").GetString() ?? "");
            var downloads = file.GetProperty("downloads").EnumerateArray()
                .Select(item => item.GetString()).OfType<string>().ToArray();
            var hashes = file.TryGetProperty("hashes", out var hashElement)
                ? hashElement : default;
            var target = Path.Combine(destination, relative);
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            if (hashes.ValueKind == JsonValueKind.Object && await MatchesHashAsync(target, hashes, token))
            {
                progress?.Report(++completed / (double)Math.Max(files.Length, 1));
                continue;
            }
            var url = downloads.Select(TryAllowedUrl).FirstOrDefault(item => item != null)
                ?? throw new InvalidDataException($"整合包文件没有受支持的下载地址：{relative}");
            var temp = target + $".{Guid.NewGuid():N}.part";
            try
            {
                using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
                response.EnsureSuccessStatusCode();
                await using (var input = await response.Content.ReadAsStreamAsync(token))
                await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                    await input.CopyToAsync(output, token);
                if (hashes.ValueKind != JsonValueKind.Object || !await MatchesHashAsync(temp, hashes, token))
                    throw new LauncherException(LauncherError.ContentChecksumMismatch);
                File.Move(temp, target, true);
            }
            finally
            {
                File.Delete(temp);
            }
            progress?.Report(++completed / (double)Math.Max(files.Length, 1));
        }

        ExtractOverrides(zip, destination, "overrides");
        ExtractOverrides(zip, destination, "client-overrides");
        return new ModrinthPackManifest(root.GetProperty("name").GetString() ?? Path.GetFileNameWithoutExtension(archive),
            minecraft.GetString()!, ReadLoader(dependencies, out var loaderVersion), loaderVersion);
    }

    public static void ExtractZip(string archive, string destination)
    {
        using var zip = ZipFile.OpenRead(archive);
        var root = zip.Entries.Where(entry => entry.Length > 0)
            .Select(entry => entry.FullName.Split('/', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault())
            .Where(item => item != null).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
        var prefix = root.Length == 1 && string.Equals(root[0], ".minecraft", StringComparison.OrdinalIgnoreCase)
            ? ".minecraft/" : "";
        foreach (var entry in zip.Entries)
        {
            if (entry.Length == 0) continue;
            var name = entry.FullName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
                ? entry.FullName[prefix.Length..] : entry.FullName;
            var target = Path.Combine(destination, SafeRelative(name));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    private static void ExtractOverrides(ZipArchive zip, string destination, string folder)
    {
        var prefix = folder + "/";
        foreach (var entry in zip.Entries.Where(entry => entry.FullName.StartsWith(prefix,
                     StringComparison.OrdinalIgnoreCase) && entry.Length > 0))
        {
            var target = Path.Combine(destination, SafeRelative(entry.FullName[prefix.Length..]));
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            entry.ExtractToFile(target, true);
        }
    }

    private static LoaderType? ReadLoader(JsonElement dependencies, out string? version)
    {
        foreach (var (key, loader) in new[]
        {
            ("fabric-loader", LoaderType.Fabric), ("quilt-loader", LoaderType.Quilt),
            ("forge", LoaderType.Forge), ("neoforge", LoaderType.NeoForge)
        })
        {
            if (dependencies.TryGetProperty(key, out var value) && !string.IsNullOrWhiteSpace(value.GetString()))
            {
                version = value.GetString();
                return loader;
            }
        }
        version = null;
        return null;
    }

    private static Uri? TryAllowedUrl(string value) =>
        Uri.TryCreate(value, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps &&
        uri.Host == "cdn.modrinth.com" ? uri : null;

    private static string SafeRelative(string value)
    {
        var normalized = value.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(normalized) || Path.IsPathRooted(normalized) ||
            normalized.Split(Path.DirectorySeparatorChar).Any(part => part is "" or "." or ".."))
            throw new InvalidDataException("整合包包含无效路径。");
        return normalized;
    }

    private static async Task<bool> MatchesHashAsync(string path, JsonElement hashes, CancellationToken token)
    {
        if (!File.Exists(path)) return false;
        if (hashes.TryGetProperty("sha512", out var sha512))
        {
            await using var stream = File.OpenRead(path);
            return Convert.ToHexStringLower(await SHA512.HashDataAsync(stream, token))
                .Equals(sha512.GetString(), StringComparison.OrdinalIgnoreCase);
        }
        if (hashes.TryGetProperty("sha1", out var sha1))
        {
            await using var stream = File.OpenRead(path);
            return Convert.ToHexStringLower(await SHA1.HashDataAsync(stream, token))
                .Equals(sha1.GetString(), StringComparison.OrdinalIgnoreCase);
        }
        return false;
    }
}
