using System.Net;
using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace SylphLauncher.Core;

public sealed record LauncherArticle(string Title, string Date, string? Text, string? ShortText,
    string? ReadMoreLink, string? ContentPath, string? Version, string? Type, string? Category)
{
    public string Subtitle => $"{Date?.Split('T')[0]}    {Version ?? Category}";
    public Uri? Link => Uri.TryCreate(ReadMoreLink, UriKind.Absolute, out var link) &&
        link.Scheme == "https" && link.Host is "www.minecraft.net" or "minecraft.net" ? link : null;
}

public sealed class LauncherContent
{
    private static readonly HttpClient Client = new() { BaseAddress = new Uri("https://launchercontent.mojang.com/v2/") };
    private sealed record Feed(LauncherArticle[] Entries);
    private sealed record ArticleBody(string Body);

    public static async Task<LauncherArticle[]> LoadAsync(bool updates, CancellationToken token)
    {
        var feed = await Client.GetFromJsonAsync<Feed>(updates ? "javaPatchNotes.json" : "news.json", token);
        return feed?.Entries.Where(entry => updates || entry.Category != "Minecraft for Windows").ToArray() ?? [];
    }

    public static async Task<string> ReadAsync(LauncherArticle article, CancellationToken token)
    {
        if (article.ContentPath is not { } path || !Regex.IsMatch(path, @"^javaPatchNotes/[\w.-]+\.json$"))
            return article.Text ?? article.ShortText ?? "";
        var detail = await Client.GetFromJsonAsync<ArticleBody>(path, token);
        var html = detail?.Body ?? article.ShortText ?? "";
        var text = Regex.Replace(html, @"<br\s*/?>|</(?:p|li|h[1-6])>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", "", RegexOptions.NonBacktracking);
        return WebUtility.HtmlDecode(Regex.Replace(text, @"\n{3,}", "\n\n")).Trim();
    }
}
