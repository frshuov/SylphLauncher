using System.Net;
using System.Text.RegularExpressions;
using Avalonia.Data.Converters;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop;

public static class DisplayText
{
    public static FuncValueConverter<LauncherStorageMode, string> StorageModeName { get; } = new(mode => mode switch
    {
        LauncherStorageMode.OfficialCompatible => "官方启动器兼容模式",
        LauncherStorageMode.ManagedInstances => "Sylph 实例模式",
        _ => "自定义游戏目录"
    });
    public static FuncValueConverter<DownloadSource, string> SourceName { get; } = new(source =>
        source == DownloadSource.BmclApi ? "BMCLAPI 优先" : "官方源");
    public static FuncValueConverter<InstanceKind, string> InstanceKindName { get; } = new(kind => kind switch
    {
        InstanceKind.Modpack => "整合包",
        InstanceKind.Server => "服务器",
        _ => "自定义"
    });

    public static FuncValueConverter<GameVersion, string> VersionType { get; } = new(version => version switch
    {
        { LatestRelease: true } => "最新正式版",
        { LatestSnapshot: true } => "最新快照",
        { Kind: VersionKind.Release } => "正式版",
        { Kind: VersionKind.Historical } => "远古版本",
        { Kind: VersionKind.Snapshot } => "快照",
        { Kind: VersionKind.Custom } => "本地版本",
        _ => "未选择"
    });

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
