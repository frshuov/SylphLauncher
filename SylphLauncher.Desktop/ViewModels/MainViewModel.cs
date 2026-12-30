using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel : ViewModelBase
{
    private GameLauncher _launcher;
    private CancellationTokenSource? _operation;
    private bool _selecting;

    public MainViewModel(LauncherSettings settings)
    {
        Settings = settings;
        SelectedSkin = settings.Skins.FirstOrDefault();
        _launcher = new GameLauncher(settings.GameDirectory);
        Current = settings.Installations.FirstOrDefault(i => i.Id == settings.SelectedId)
            ?? settings.Installations[0];
        Versions.PropertyChanged += (_, change) =>
        {
            if (_selecting || change.PropertyName != nameof(Versions.Selected) || Versions.Selected == null)
                return;
            Current.Version = Versions.Selected.Id;
            if (Current.Channel != 0 && Versions.Latest(Current.Channel) != Current.Version)
            {
                Current.Channel = 0;
                OnPropertyChanged(nameof(Channel));
            }
        };
    }

    public LauncherSettings Settings { get; }
    public VersionListViewModel Versions { get; } = new();
    public NewsViewModel News { get; } = new();
    public string GameDirectory => _launcher.GameDirectory;
    public string WorkingDirectory => _launcher.GetWorkingDirectory(
        Versions.Selected?.Id ?? Current.Version ?? "default", Current.Launch);
    public RecentWorld[] Recent => Current.Recent.OrderByDescending(item => item.Pinned).ToArray();

    [ObservableProperty] public partial Installation Current { get; private set; }
    [ObservableProperty] public partial int Page { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "";
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIndeterminate))]
    public partial double Progress { get; private set; }
    public bool IsIndeterminate => Progress <= 0 || Progress >= 1;

    public int Channel
    {
        get => Current.Channel;
        set
        {
            if (value is < 0 or > 2 || Current.Channel == value)
                return;
            Current.Channel = value;
            OnPropertyChanged();
            if (value != 0)
                SelectVersion();
        }
    }

    public void SelectInstallation(Installation installation)
    {
        if (Current == installation || IsBusy) return;
        Current = installation;
        LocalWorlds = [];
        SelectedWorld = null;
        Settings.SelectedId = installation.Id;
        OnPropertyChanged(nameof(Channel));
        OnPropertyChanged(nameof(Recent));
        SelectVersion();
        LogText = "";
    }

    [RelayCommand]
    private void NewInstallation(string? mode)
    {
        var installation = mode == "copy" ? Current.Copy() : new Installation
        {
            Name = $"新配置 {Settings.Installations.Count + 1}",
            Version = Versions.Selected?.Id
        };
        Settings.Installations.Add(installation);
        SelectInstallation(installation);
        Page = 1;
    }

    public void RemoveInstallation()
    {
        if (Settings.Installations.Count <= 1 || IsBusy) return;
        var previous = Current;
        SelectInstallation(Settings.Installations.First(i => i != previous));
        Settings.Installations.Remove(previous);
        previous.Icon?.Dispose();
        Save();
    }

    private void SelectVersion()
    {
        _selecting = true;
        try
        {
            var id = Current.Channel == 0 ? Current.Version : Versions.Latest(Current.Channel) ?? Current.Version;
            Versions.Select(id);
            if (id != null && Versions.Selected?.Id != id)
            {
                Versions.Selected = null;
                Status = $"找不到 {id}，请刷新或选择其他版本。";
            }
            else if (Versions.Selected != null)
                Current.Version = Versions.Selected.Id;
        }
        finally
        {
            _selecting = false;
        }
    }

    public async Task InitializeAsync()
    {
        await LoadVersionsAsync(Settings.LocalOnly);
        if (!string.IsNullOrWhiteSpace(Settings.ClientId))
            await RestoreAccountsAsync();
    }

    public async Task ChangeDirectoryAsync(string directory)
    {
        _launcher = new GameLauncher(directory);
        Settings.GameDirectory = GameDirectory;
        LogText = "";
        OnPropertyChanged(nameof(GameDirectory));
        await LoadVersionsAsync(Settings.LocalOnly);
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadVersionsAsync(false);

    private Task LoadVersionsAsync(bool localOnly) => RunAsync("正在获取版本列表…", async token =>
    {
        var versions = _launcher.GetLocalVersions();
        if (!localOnly)
        {
            try
            {
                versions = await _launcher.GetVersionsAsync(token);
                Status = "请选择版本，可直接安装或启动。";
            }
            catch (Exception ex) when (!token.IsCancellationRequested && versions.Count > 0)
            {
                Settings.LocalOnly = true;
                Status = $"无法获取在线列表，已切换为本地启动。{ErrorMessages.For(ex)}";
            }
        }
        else Status = versions.Count == 0 ? "本地没有版本，点击刷新获取在线列表。" : "已载入本地版本。";

        _selecting = true;
        Versions.Replace(versions, Current.Version);
        SelectVersion();
    });

    [RelayCommand]
    private Task QueryLoadersAsync() => RunAsync("正在查询可用的加载器…", async token =>
    {
        var version = GetSelectedVersion();
        Versions.SetLoaders([]);
        var loaders = await ModLoader.GetVersionsAsync(Versions.LoaderType, version.Id, token);
        Versions.SetLoaders(loaders);
        Status = loaders.Count == 0 ? "没有兼容的加载器。" : $"找到 {loaders.Count} 个可用版本。";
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
        var id = await Task.Run(() =>
            _launcher.InstallAsync(version.Id, Current.Launch, loader, progress, token), token);
        Versions.MarkInstalled(version.Id);
        if (id != version.Id)
            Versions.MarkInstalled(id);
        Status = $"{id} 已安装。";
    });

    [RelayCommand]
    private Task LaunchAsync(RecentWorld? recent) => RunAsync("正在准备启动…", async token =>
    {
        var version = recent == null ? GetSelectedVersion() : Versions.Find(recent.Version)
            ?? throw new InvalidOperationException("找不到上次游玩的版本，请刷新版本列表。");
        var player = await GetPlayerAsync(token);
        if (Settings.LocalOnly && !version.IsLocal)
            throw new InvalidOperationException("请先安装此版本，或取消仅使用本地文件。");

        if (player.IsDemo && !version.LatestRelease)
            throw new InvalidOperationException("试玩需要最新正式版。请选择「跟随最新正式版」。");
        var progress = new Progress<double>(value => Progress = value);
        var log = Settings.EnableQuickPlay && !player.IsDemo
            ? Path.Combine(LauncherSettings.Root, "quickPlay", $"{Guid.NewGuid():N}.json") : null;
        if (log != null) Directory.CreateDirectory(Path.GetDirectoryName(log)!);
        Status = "正在检查游戏和 Java…";
        var launch = player.IsDemo ? new LaunchOptions { WorkingDirectory = "demo" } : Current.Launch;
        lock (_output) _output.Clear();
        using var game = await Task.Run(() => _launcher.LaunchAsync(version.Id, player, launch,
            Settings.LocalOnly, progress, token, recent?.World, log, AppendOutput), token);
        IsRunning = true;
        if (!version.IsLocal && Versions.Selected?.Id == version.Id)
            Versions.MarkInstalled(version.Id);
        Current.LastPlayed = DateTimeOffset.Now;
        var position = Settings.Installations.IndexOf(Current);
        if (position > 0)
            Settings.Installations.Move(position, 0);
        LogText = "";
        ShowOutput = true;
        Save();
        Status = $"Minecraft {version.Id} 正在运行。";
        if (Settings.OpenLogOnLaunch) Page = 4;
        await game.WaitForExitAsync();
        lock (_output) LogText = _output.ToString();
        if (game.ExitCode != 0)
            Page = 4;
        Status = game.ExitCode == 0 ? "游戏已退出。" : $"游戏异常退出，退出码 {game.ExitCode}。请查看游戏日志。";
        if (log != null && File.Exists(log))
        {
            try
            {
                var world = QuickPlay.ReadLog(log);
                if (world != null)
                {
                    Current.Remember(world, version.Id);
                    OnPropertyChanged(nameof(Recent));
                    Settings.Save();
                }
            }
            finally
            {
                File.Delete(log);
            }
        }
    });

    [RelayCommand]
    private void Pin(RecentWorld item)
    {
        var index = Current.Recent.IndexOf(item);
        if (index < 0) return;
        Current.Recent[index] = item with { Pinned = !item.Pinned };
        OnPropertyChanged(nameof(Recent));
    }

    [RelayCommand]
    private void ForgetWorld(RecentWorld item)
    {
        Current.Recent.Remove(item);
        OnPropertyChanged(nameof(Recent));
    }

    private GameVersion GetSelectedVersion() =>
        Versions.Selected ?? throw new InvalidOperationException("请先选择游戏版本。");

    private async Task RunAsync(string message, Func<CancellationToken, Task> action)
    {
        if (IsBusy) return;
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
            Status = ErrorMessages.For(ex);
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
            Settings.SelectedId = Current.Id;
            Settings.Save();
            Status = "设置已保存。";
        }
        catch (Exception ex)
        {
            Status = $"保存设置失败。{ex.Message}";
        }
    }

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
            Status = ErrorMessages.For(ex);
        }
    }

    [ObservableProperty] public partial string LogText { get; private set; } = "";
    [ObservableProperty] public partial bool ShowOutput { get; set; }
    private readonly StringBuilder _output = new();

    private void AppendOutput(string line)
    {
        lock (_output)
        {
            _output.AppendLine(line);
            if (_output.Length > 160 * 1024)
                _output.Remove(0, _output.Length - 128 * 1024);
        }
    }

    partial void OnShowOutputChanged(bool value) => ReadLogCommand.Execute(null);

    [RelayCommand]
    private async Task ReadLogAsync()
    {
        if (ShowOutput)
        {
            lock (_output) LogText = _output.ToString();
            return;
        }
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
            var text = await reader.ReadToEndAsync();
            if (!ShowOutput) LogText = text;
        }
        catch (LauncherException ex)
        {
            LogText = ErrorMessages.For(ex);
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
