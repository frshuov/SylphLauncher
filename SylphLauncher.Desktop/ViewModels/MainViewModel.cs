using System;
using System.Diagnostics;
using System.Collections.Generic;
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
    private string ActiveGameDirectory => Settings.GetGameDirectory(Current);
    private GameLauncher Launcher => new(ActiveGameDirectory, Settings.DownloadSource, Settings.ParallelDownloads);
    private CancellationTokenSource? _operation;

    public MainViewModel(LauncherSettings settings)
    {
        Settings = settings;
        SelectedSkin = settings.Skins.FirstOrDefault();
        Current = settings.Installations.FirstOrDefault(i => i.Id == settings.SelectedId)
            ?? settings.Installations[0];
        foreach (var installation in settings.Installations)
            WatchInstallation(installation);
        RefreshInstanceLibrary();
        Versions.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName == nameof(Versions.Selected))
                OnPropertyChanged(nameof(PlayLabel));
            if (_selecting || change.PropertyName != nameof(Versions.Selected) || Versions.Selected == null)
                return;
            Current.Version = Versions.Selected.Id;
            if (Current.Channel != 0 && Versions.Latest(Current.Channel) != Current.Version)
            {
                Current.Channel = 0;
                OnPropertyChanged(nameof(Channel));
            }
        };
        Settings.PropertyChanged += (_, change) =>
        {
            if (change.PropertyName is not (nameof(LauncherSettings.StorageMode) or nameof(LauncherSettings.ManagedRoot)))
                return;
            OnPropertyChanged(nameof(IsManagedMode));
            OnPropertyChanged(nameof(ManagedInstancePath));
            OnPropertyChanged(nameof(GameDirectory));
            _ = ReloadStorageAsync();
        };
    }

    public LauncherSettings Settings { get; }
    public NewsViewModel News { get; } = new();
    public string GameDirectory => ActiveGameDirectory;
    public LauncherStorageMode[] StorageModes { get; } = Enum.GetValues<LauncherStorageMode>();
    public InstanceKind[] InstanceKinds { get; } = Enum.GetValues<InstanceKind>();
    public string[] InstanceFilters { get; } = ["全部实例", "整合包", "服务器", "自定义"];
    public string[] InstanceSorts { get; } = ["最近游玩", "名称", "版本"];
    [ObservableProperty] public partial string InstanceFilter { get; set; } = "全部实例";
    [ObservableProperty] public partial string InstanceSort { get; set; } = "最近游玩";
    [ObservableProperty] public partial string InstanceSearch { get; set; } = "";
    [ObservableProperty] public partial string InstanceGroup { get; set; } = "全部分组";
    [ObservableProperty] public partial Installation[] VisibleInstallations { get; private set; } = [];
    [ObservableProperty] public partial string[] InstanceGroups { get; private set; } = ["全部分组"];
    public bool IsManagedMode => Settings.StorageMode == LauncherStorageMode.ManagedInstances;
    public string ManagedInstancePath => IsManagedMode ? ActiveGameDirectory : "";
    public string WorkingDirectory => Launcher.GetWorkingDirectory(
        Versions.Selected?.Id ?? Current.Version ?? "default", EffectiveLaunchOptions());
    public RecentWorld[] Recent => Current.Recent.OrderByDescending(item => item.Pinned).ToArray();

    [ObservableProperty] public partial Installation Current { get; private set; }
    [ObservableProperty] public partial int Page { get; set; }
    [ObservableProperty] public partial string Status { get; set; } = "准备就绪";
    [ObservableProperty] public partial bool IsBusy { get; private set; }
    [ObservableProperty] public partial bool IsRunning { get; private set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsIndeterminate))]
    public partial double Progress { get; private set; }
    public bool IsIndeterminate => Progress <= 0 || Progress >= 1;

    public async Task InitializeAsync()
    {
        await LoadVersionsAsync(Settings.LocalOnly);
        if (!string.IsNullOrWhiteSpace(Settings.ClientId))
            await RestoreAccountsAsync();
    }

    partial void OnInstanceFilterChanged(string value) => RefreshInstanceLibrary();
    partial void OnInstanceSortChanged(string value) => RefreshInstanceLibrary();
    partial void OnInstanceSearchChanged(string value) => RefreshInstanceLibrary();
    partial void OnInstanceGroupChanged(string value) => RefreshInstanceLibrary();

    private void RefreshInstanceLibrary()
    {
        var groups = Settings.Installations.Select(instance => instance.Group.Trim())
            .Where(group => group.Length > 0).Distinct(StringComparer.OrdinalIgnoreCase)
            .OrderBy(group => group, StringComparer.OrdinalIgnoreCase).ToList();
        groups.Insert(0, "全部分组");
        InstanceGroups = groups.ToArray();
        if (!InstanceGroups.Contains(InstanceGroup, StringComparer.OrdinalIgnoreCase))
            InstanceGroup = "全部分组";

        IEnumerable<Installation> result = Settings.Installations;
        result = InstanceFilter switch
        {
            "整合包" => result.Where(instance => instance.Kind == InstanceKind.Modpack),
            "服务器" => result.Where(instance => instance.Kind == InstanceKind.Server),
            "自定义" => result.Where(instance => instance.Kind == InstanceKind.Custom),
            _ => result
        };
        if (InstanceGroup != "全部分组")
            result = result.Where(instance => string.Equals(instance.Group.Trim(), InstanceGroup,
                StringComparison.OrdinalIgnoreCase));
        if (!string.IsNullOrWhiteSpace(InstanceSearch))
            result = result.Where(instance => instance.Name.Contains(InstanceSearch.Trim(),
                StringComparison.OrdinalIgnoreCase));
        result = InstanceSort switch
        {
            "名称" => result.OrderBy(instance => instance.Name, StringComparer.OrdinalIgnoreCase),
            "版本" => result.OrderByDescending(instance => instance.Version, StringComparer.OrdinalIgnoreCase),
            _ => result.OrderByDescending(instance => instance.LastPlayed)
                .ThenBy(instance => instance.Name, StringComparer.OrdinalIgnoreCase)
        };
        VisibleInstallations = result.ToArray();
    }

    private void WatchInstallation(Installation installation) => installation.PropertyChanged += (_, change) =>
    {
        if (change.PropertyName is nameof(Installation.Name) or nameof(Installation.Group) or nameof(Installation.Kind))
            RefreshInstanceLibrary();
    };

    [RelayCommand]
    private void Navigate(int page) => Page = page;

    [RelayCommand]
    private Task PlayAsync()
    {
        if (Versions.Selected == null)
        {
            Page = Pages.Downloads;
            return Task.CompletedTask;
        }
        if (!Versions.Selected.IsLocal && Account == null)
            return InstallVersionAsync(Versions.Selected, null);
        return LaunchAsync(null);
    }

    public string PlayLabel => Versions.Selected switch
    {
        null => "下载游戏",
        { IsLocal: false } when Account == null => "安装游戏",
        _ => LaunchLabel
    };

    [RelayCommand]
    private Task LaunchAsync(RecentWorld? recent) => RunAsync("正在准备启动…", async token =>
    {
        var version = recent == null ? GetSelectedVersion() : Versions.Find(recent.Version)
            ?? throw new InvalidOperationException("找不到上次游玩的版本，请刷新版本列表。");
        if (Account == null && string.IsNullOrWhiteSpace(Settings.ClientId))
        {
            Page = Pages.Accounts;
            Status = "启动游戏需要登录，可先在下载页安装或修复文件。";
            return;
        }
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
        var launch = player.IsDemo ? new LaunchOptions { WorkingDirectory = "demo" } : EffectiveLaunchOptions();
        lock (_output) _output.Clear();
        using var game = await Task.Run(() => Launcher.LaunchAsync(version.Id, player, launch,
            Settings.LocalOnly, progress, token, recent?.World, log, AppendOutput), token);
        IsRunning = true;
        Progress = 0;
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
        if (Settings.OpenLogOnLaunch) Page = Pages.Logs;
        await game.WaitForExitAsync();
        lock (_output) LogText = _output.ToString();
        if (game.ExitCode != 0)
            Page = Pages.Logs;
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
            Progress = 0;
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
            var path = folder switch
            {
                null => GameDirectory,
                "version" when Versions.LocalSelection is { } version => Path.Combine(GameDirectory, "versions", version.Id),
                _ => Path.Combine(WorkingDirectory, folder)
            };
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
