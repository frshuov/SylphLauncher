using System;
using System.Net;
using System.Net.Http;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop;

internal static class ErrorMessages
{
    public static string For(Exception error) => error switch
    {
        LauncherException launcher => For(launcher.Code),
        HttpRequestException { StatusCode: HttpStatusCode.Unauthorized } => For(LauncherError.SessionExpired),
        HttpRequestException { StatusCode: HttpStatusCode.Forbidden } => "服务拒绝了请求，请检查应用授权和账号设置。",
        HttpRequestException { StatusCode: HttpStatusCode.TooManyRequests } => "请求过于频繁，请稍后再试。",
        HttpRequestException { StatusCode: { } status } => $"服务请求失败（HTTP {(int)status}）。",
        _ => error.Message
    };

    private static string For(LauncherError code) => code switch
    {
        LauncherError.InvalidClientId => "请先在账号管理中填写微软应用的客户端 ID。",
        LauncherError.ClientNotConfigured => "请先配置微软客户端 ID。",
        LauncherError.AccountNotFound => "找不到已保存的账号，请重新登录。",
        LauncherError.MissingMinecraftToken => "未获取到 Minecraft 登录令牌。",
        LauncherError.SignInRequired => "请先登录微软账号。",
        LauncherError.SessionExpired => "登录已过期，请重新登录。",
        LauncherError.OnlineAccountRequired => "请使用拥有 Java 版的账号在线登录。",
        LauncherError.OfflineLicenseUnavailable => "没有有效的本机授权，请联网登录。",
        LauncherError.InvalidEntitlements => "无法读取游戏许可。",
        LauncherError.InvalidProfile => "无法读取 Java 版玩家档案。",
        LauncherError.ProfileNotFound => "请先在 minecraft.net 创建 Java 版玩家档案。",

        LauncherError.InvalidVersion => "无效的游戏版本名。",
        LauncherError.VersionInUse => "其他本地版本仍需要这个基础版本，请先归档依赖它的版本。",
        LauncherError.LoaderVersionMismatch => "加载器与所选游戏版本不匹配。",
        LauncherError.InvalidMemory => "最大内存必须为正数，且不能小于初始内存。",
        LauncherError.InvalidResolution => "窗口宽度和高度必须为正数。",
        LauncherError.InvalidPort => "端口范围为 1 至 65535。",
        LauncherError.InvalidServer => "请只填写服务器域名或 IP 地址，端口单独填写。",
        LauncherError.SelectedJavaNotFound => "找不到所选的 Java 可执行文件。",
        LauncherError.JavaNotFound => "未找到 Java，请安装或修复游戏，或在设置中指定 Java。",
        LauncherError.GameJarNotFound => "缺少游戏主文件，请先修复游戏。",
        LauncherError.JavaStartFailed => "无法启动 Java 进程。",
        LauncherError.OfflineLaunchRestricted => "离线时只能运行本地游戏。",
        LauncherError.DemoLaunchRestricted => "试玩仅支持在线启动最新原版，使用默认 Java 和参数。",
        LauncherError.DemoRequiresLatestRelease => "请选择最新正式版试玩。",

        LauncherError.QuickPlayLogTooLarge => "快速启动记录过大。",
        LauncherError.InvalidQuickPlayTarget => "快速启动目标无效。",
        LauncherError.QuickPlayUnsupported => "当前版本不支持该快速启动方式。",
        LauncherError.InvalidRealmRequest => "请先刷新正式版列表并检查账号。",
        LauncherError.CannotLeaveRealm => "只能退出由其他玩家拥有的 Realm。",

        LauncherError.UnofficialVersion => "只能下载官方版本的服务端。",
        LauncherError.ServerUnavailable => "此版本没有官方服务端。",
        LauncherError.DownloadChecksumMismatch => "下载的文件未通过校验，请检查网络或切换下载源后重试。",
        LauncherError.ContentDownloadFailed => "资源下载地址不受信任，已拒绝安装。",
        LauncherError.ContentChecksumMismatch => "资源文件校验失败，未安装到实例。",
        _ => $"启动器错误（{code}）。"
    };
}
