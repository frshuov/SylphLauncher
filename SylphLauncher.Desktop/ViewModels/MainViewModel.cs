using System;
using System.Diagnostics;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel(LauncherSettings settings) : ViewModelBase
{
    private GameLauncher _launcher = new(settings.GameDirectory);
    private CancellationTokenSource? _operation;

    public LauncherSettings Settings { get; } = settings;
    public VersionListViewModel Versions { get; } = new();
    public string GameDirectory => _launcher.GameDirectory;

    [ObservableProperty] public partial GameAccount? Account { get; private set; }
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIndeterminate))]
    public partial double Progress { get; private set; }

    public bool IsIndeterminate => Progress is <= 0 or >= 1;
    [ObservableProperty] public partial string LogText { get; private set; } = "";

    public Task InitializeAsync() => LoadVersionsAsync(Settings.LocalOnly);

    public Task ChangeDirectoryAsync(string directory)
    {
        _launcher = new GameLauncher(directory);
        Settings.GameDirectory = GameDirectory;
        Settings.Version = null;
        LogText = "";
        OnPropertyChanged(nameof(GameDirectory));
        Versions.Replace([], null);
        return InitializeAsync();
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadVersionsAsync(false);

    private Task LoadVersionsAsync(bool localOnly) => RunAsync("正在获取版本列表…", async token =>
    {
        var selected = Versions.Selected?.Id ?? Settings.Version;
        var local = _launcher.GetLocalVersions();
        Versions.Replace(local, selected);
        if (localOnly)
        {
            Status = local.Count == 0 ? "本地没有版本，点击刷新获取在线列表。" : "已载入本地版本。";
            return;
        }

        try
        {
            var versions = await _launcher.GetVersionsAsync(token);
            Versions.Replace(versions, selected);
            Status = "首次启动会自动下载游戏和 Java。";
        }
        catch (Exception ex) when (!token.IsCancellationRequested && local.Count > 0)
        {
            Settings.LocalOnly = true;
            Status = $"无法获取在线列表，已切换为本地启动。{ex.Message}";
        }
    });

    [RelayCommand]
    private Task SignInAsync() => RunAsync("请在浏览器中完成微软登录…", async token =>
    {
        Account = await GameAccount.SignInAsync(Settings.ClientId, token);
        Status = $"已登录 {Account.Name}。关闭启动器后需重新登录。";
    });

    [RelayCommand]
    private void SignOut()
    {
        Account = null;
        Status = "已退出微软账号。";
    }

    [RelayCommand]
    private Task QueryLoadersAsync() => RunAsync("正在查询兼容的加载器…", async token =>
    {
        var version = GetSelectedVersion();
        Versions.SetLoaders([]);
        var loaders = await ModLoader.GetVersionsAsync(Versions.LoaderType, version.Id, token);
        Versions.SetLoaders(loaders);
        Status = loaders.Count == 0 ? "没有兼容的加载器。" : $"找到 {loaders.Count} 个兼容版本。";
    });

    [RelayCommand]
    private Task InstallAsync() => InstallVersionAsync(null);

    [RelayCommand]
    private Task InstallLoaderAsync() => Versions.SelectedLoader is { } loader
        ? InstallVersionAsync(loader)
        : Task.CompletedTask;

    private Task InstallVersionAsync(ModLoader? loader) => RunAsync("正在检查并安装游戏文件…", async token =>
    {
        var version = GetSelectedVersion();
        var progress = new Progress<double>(value => Progress = value);
        if (loader != null)
            Status = $"正在安装 {version.Id} 和 {loader.Type} {loader.Version}…";
        var id = await Task.Run(() =>
            _launcher.InstallAsync(version.Id, Settings.Launch, loader, progress, token), token);
        Versions.MarkInstalled(version.Id);
        if (id != version.Id)
            Versions.MarkInstalled(id);
        Status = $"{id} 已安装。";
    });

    [RelayCommand]
    private Task LaunchAsync() => RunAsync("正在准备启动…", async token =>
    {
        var version = GetSelectedVersion();
        if (Settings.LocalOnly && !version.IsLocal)
            throw new InvalidOperationException("请先安装此版本，或取消仅使用本地文件。");

        var player = Account ?? new GameAccount(new OfflinePlayer(Settings.PlayerName.Trim()));
        var progress = new Progress<double>(value => Progress = value);
        if (!Settings.LocalOnly)
            Status = "正在检查并补齐游戏文件…";
        using var game = await Task.Run(() => _launcher.LaunchAsync(version.Id, player,
            Settings.Launch, Settings.LocalOnly, progress, token), token);

        IsRunning = true;
        if (!version.IsLocal)
            Versions.MarkInstalled(version.Id);
        LogText = "";
        Status = $"Minecraft {version.Id} 正在运行";
        await game.WaitForExitAsync();
        Status = game.ExitCode == 0 ? "游戏已退出。" : $"游戏异常退出，退出码 {game.ExitCode}。请查看游戏日志。";
    });

    private GameVersion GetSelectedVersion() =>
        Versions.Selected ?? throw new InvalidOperationException("请先选择游戏版本。");

    private async Task RunAsync(string message, Func<CancellationToken, Task> action)
    {
        if (IsBusy)
            return;

        using var operation = new CancellationTokenSource();
        _operation = operation;
        IsBusy = true;
        Status = message;
        Progress = 0;
        try
        {
            await action(operation.Token);
        }
        catch (OperationCanceledException) when (operation.IsCancellationRequested)
        {
            Status = "操作已取消。";
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
        finally
        {
            _operation = null;
            IsRunning = false;
            IsBusy = false;
        }
    }

    [RelayCommand]
    public void Cancel() => _operation?.Cancel();

    [RelayCommand]
    public void Save()
    {
        try
        {
            Settings.Version = Versions.Selected?.Id ?? Settings.Version;
            Settings.Save();
            Status = "设置已保存。";
        }
        catch (Exception ex)
        {
            Status = $"保存设置失败。{ex.Message}";
        }
    }

    private string WorkingDirectory => Versions.Selected is { } version
        ? _launcher.GetWorkingDirectory(version.Id, Settings.Launch.IsolateVersions)
        : GameDirectory;

    [RelayCommand]
    private void OpenFolder(string? folder)
    {
        try
        {
            var path = folder == null ? GameDirectory : Path.Combine(WorkingDirectory, folder);
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private async Task ReadLogAsync()
    {
        try
        {
            var path = Path.Combine(WorkingDirectory, "logs", "latest.log");
            using var stream = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            const int limit = 128 * 1024;
            if (stream.Length > limit)
                stream.Seek(-limit, SeekOrigin.End);
            using var reader = new StreamReader(stream);
            if (stream.Position > 0)
                await reader.ReadLineAsync();
            LogText = await reader.ReadToEndAsync();
        }
        catch (IOException)
        {
            LogText = "当前游戏目录中还没有可读取的 latest.log。";
        }
        catch (UnauthorizedAccessException ex)
        {
            LogText = ex.Message;
        }
    }
}
