using System.Net;
using System.Text.RegularExpressions;
using Avalonia.Data.Converters;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop;

public static class DisplayText
{
    public static FuncValueConverter<Realm, string> RealmSummary { get; } = new(realm =>
    {
        if (realm == null) return "";
        var status = realm.Status switch
        {
            RealmStatus.Expired => "已过期",
            RealmStatus.Open => "开放中",
            _ => "未开放"
        };
        return $"{realm.Owner} · {status}";
    });

    public static FuncValueConverter<LauncherArticle, string> ArticleSubtitle { get; } = new(article =>
        article == null ? "" : $"{article.Date?.Split('T')[0]}    {article.Version ?? article.Category}");

    public static string ArticleBody(LauncherArticle article, string? html)
    {
        if (string.IsNullOrWhiteSpace(html))
            return article.Text ?? article.ShortText ?? "";

        var text = Regex.Replace(html, @"<br\s*/?>|</(?:p|li|h[1-6])>", "\n", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, "<[^>]+>", "", RegexOptions.NonBacktracking);
        return WebUtility.HtmlDecode(Regex.Replace(text, @"\n{3,}", "\n\n")).Trim();
    }
}
