using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text.Json.Serialization;

namespace SylphLauncher.Core;

public sealed record ModrinthProject(
    [property: JsonPropertyName("project_id")] string Id,
    [property: JsonPropertyName("title")] string Title,
    [property: JsonPropertyName("description")] string Description,
    [property: JsonPropertyName("downloads")] int Downloads,
    [property: JsonPropertyName("icon_url")] string? IconUrl);

public sealed record ModrinthFile(
    [property: JsonPropertyName("hashes")] Dictionary<string, string> Hashes,
    [property: JsonPropertyName("url")] string Url,
    [property: JsonPropertyName("filename")] string FileName,
    [property: JsonPropertyName("primary")] bool Primary,
    [property: JsonPropertyName("size")] long Size);

public sealed record ModrinthVersion(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("name")] string Name,
    [property: JsonPropertyName("version_number")] string VersionNumber,
    [property: JsonPropertyName("game_versions")] string[] GameVersions,
    [property: JsonPropertyName("loaders")] string[] Loaders,
    [property: JsonPropertyName("files")] ModrinthFile[] Files);

public sealed class ModrinthCatalog
{
    private readonly HttpClient _http;

    public ModrinthCatalog(HttpClient? http = null)
    {
        _http = http ?? new HttpClient { BaseAddress = new Uri("https://api.modrinth.com/v2/") };
        _http.BaseAddress ??= new Uri("https://api.modrinth.com/v2/");
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("SylphLauncher/0.1");
    }

    public static Uri BuildSearchUri(string query, string projectType = "mod")
    {
        var facets = Uri.EscapeDataString($"[[\"project_type:{projectType}\"]]");
        return new Uri($"https://api.modrinth.com/v2/search?query={Uri.EscapeDataString(query.Trim())}&facets={facets}&limit=20");
    }

    public async Task<IReadOnlyList<ModrinthProject>> SearchAsync(string query, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        using var response = await _http.GetAsync(BuildSearchUri(query), token);
        response.EnsureSuccessStatusCode();
        var result = await response.Content.ReadFromJsonAsync<SearchResult>(cancellationToken: token);
        return result?.Hits ?? [];
    }

    public async Task<IReadOnlyList<ModrinthVersion>> GetVersionsAsync(
        string projectId, string gameVersion, string loader, CancellationToken token)
    {
        var games = Uri.EscapeDataString($"[\"{gameVersion}\"]");
        var loaders = Uri.EscapeDataString($"[\"{loader.ToLowerInvariant()}\"]");
        var url = $"project/{Uri.EscapeDataString(projectId)}/version?game_versions={games}&loaders={loaders}";
        var result = await _http.GetFromJsonAsync<ModrinthVersion[]>(url, token);
        return result ?? [];
    }

    public async Task<string> InstallAsync(ModrinthVersion version, string directory, CancellationToken token)
    {
        var file = version.Files.FirstOrDefault(item => item.Primary) ?? version.Files.FirstOrDefault();
        if (file == null || !Uri.TryCreate(file.Url, UriKind.Absolute, out var url) ||
            url.Scheme != Uri.UriSchemeHttps || url.Host != "cdn.modrinth.com")
            throw new LauncherException(LauncherError.ContentDownloadFailed);
        Directory.CreateDirectory(directory);
        var destination = Path.Combine(directory, Path.GetFileName(file.FileName));
        var temp = destination + $".{Guid.NewGuid():N}.part";
        try
        {
            using var response = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, token);
            response.EnsureSuccessStatusCode();
            await using (var input = await response.Content.ReadAsStreamAsync(token))
            await using (var output = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                await input.CopyToAsync(output, token);
            string hash;
            string? expected;
            if (file.Hashes.TryGetValue("sha512", out var sha512))
            {
                await using var stream = File.OpenRead(temp);
                hash = Convert.ToHexStringLower(await SHA512.HashDataAsync(stream, token));
                expected = sha512;
            }
            else
            {
                await using var stream = File.OpenRead(temp);
                hash = Convert.ToHexStringLower(await SHA1.HashDataAsync(stream, token));
                expected = file.Hashes.GetValueOrDefault("sha1");
            }
            if (expected == null || !hash.Equals(expected, StringComparison.OrdinalIgnoreCase))
                throw new LauncherException(LauncherError.ContentChecksumMismatch);
            File.Move(temp, destination, true);
            return destination;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    private sealed record SearchResult([property: JsonPropertyName("hits")] ModrinthProject[] Hits);
}
