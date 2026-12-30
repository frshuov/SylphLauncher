using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace SylphLauncher.Core;

public sealed record LauncherArticle(string Title, string Date, string? Text, string? ShortText,
    string? ReadMoreLink, string? ContentPath, string? Version, string? Type, string? Category)
{
    public Uri? Link => Uri.TryCreate(ReadMoreLink, UriKind.Absolute, out var link) &&
        link.Scheme == "https" && link.Host is "www.minecraft.net" or "minecraft.net" ? link : null;
}

public static class LauncherContent
{
    private static readonly HttpClient Client = new() { BaseAddress = new Uri("https://launchercontent.mojang.com/v2/") };
    private sealed record Feed(LauncherArticle[] Entries);
    private sealed record ArticleBody(string Body);

    public static async Task<LauncherArticle[]> LoadAsync(bool updates, CancellationToken token)
    {
        var feed = await Client.GetFromJsonAsync<Feed>(updates ? "javaPatchNotes.json" : "news.json", token);
        return feed?.Entries.Where(entry => updates || entry.Category != "Minecraft for Windows").ToArray() ?? [];
    }

    public static async Task<string?> GetBodyHtmlAsync(LauncherArticle article, CancellationToken token)
    {
        if (article.ContentPath is not { } path || !Regex.IsMatch(path, @"^javaPatchNotes/[\w.-]+\.json$"))
            return null;
        var detail = await Client.GetFromJsonAsync<ArticleBody>(path, token);
        return detail?.Body;
    }
}
