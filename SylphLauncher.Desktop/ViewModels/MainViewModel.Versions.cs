using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    private bool _selecting;
    public VersionListViewModel Versions { get; } = new();
    public DownloadSource[] DownloadSources { get; } = Enum.GetValues<DownloadSource>();
    [ObservableProperty] public partial string[] JavaPaths { get; private set; } = [];
    [ObservableProperty] public partial string[] ArchivedVersions { get; private set; } = [];
    [ObservableProperty] public partial string? SelectedArchive { get; set; }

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
        OnPropertyChanged(nameof(GameDirectory));
        OnPropertyChanged(nameof(WorkingDirectory));
        OnPropertyChanged(nameof(ManagedInstancePath));
        SelectVersion();
        LogText = "";
        if (Page == Pages.Mods) ListMods();
        if (Page == Pages.Worlds) ListWorlds();
        if (Page == Pages.Logs) ReadLogCommand.Execute(null);
    }

    [RelayCommand]
    private void NewInstallation(string? mode)
    {
        var installation = mode == "copy"
            ? Current.Copy(Settings.StorageMode == LauncherStorageMode.OfficialCompatible
                ? Guid.NewGuid().ToString("N") : null)
            : new Installation
        {
            Name = $"新配置 {Settings.Installations.Count + 1}",
            Version = Versions.Selected?.Id,
            Launch = Settings.DefaultLaunch.Copy(),
            OfficialProfileId = Settings.StorageMode == LauncherStorageMode.OfficialCompatible
                ? Guid.NewGuid().ToString("N") : null
        };
        Settings.Installations.Add(installation);
        WatchInstallation(installation);
        RefreshInstanceLibrary();
        SelectInstallation(installation);
        Page = Pages.Profiles;
    }

    public void RemoveInstallation(bool deleteFiles = false)
    {
        if (Settings.Installations.Count <= 1 || IsBusy) return;
        var previous = Current;
        var directory = Settings.GetGameDirectory(previous);
        SelectInstallation(Settings.Installations.First(i => i != previous));
        Settings.Installations.Remove(previous);
        RefreshInstanceLibrary();
        previous.Icon?.Dispose();
        if (deleteFiles && !string.Equals(Path.GetFullPath(directory), Path.GetFullPath(Settings.OfficialDirectory),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) &&
            Directory.Exists(directory))
            Directory.Delete(directory, true);
        Save();
    }

    public Task ImportInstanceAsync(string directory) => RunAsync("正在导入实例…", async token =>
    {
        var fullPath = Path.GetFullPath(directory);
        if (!Directory.Exists(fullPath))
            throw new DirectoryNotFoundException(fullPath);
        if (Settings.Installations.Any(instance => instance.ExternalDirectory != null &&
            string.Equals(Path.GetFullPath(instance.ExternalDirectory), fullPath,
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal)))
            throw new InvalidOperationException("这个目录已经存在于实例库中。");
        var installation = new Installation
        {
            Name = new DirectoryInfo(fullPath).Name,
            ExternalDirectory = fullPath,
            Version = new GameLauncher(fullPath).GetLocalVersions()
                .OrderByDescending(version => version.Id, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault()?.Id,
            SourceId = "local-folder"
        };
        Settings.Installations.Add(installation);
        WatchInstallation(installation);
        RefreshInstanceLibrary();
        SelectInstallation(installation);
        Settings.Save();
        Status = $"已导入实例「{installation.Name}」。";
        await Task.CompletedTask;
    });

    public Task ImportPackageAsync(string archive) => RunAsync("正在导入整合包…", async token =>
    {
        var fullPath = Path.GetFullPath(archive);
        if (!File.Exists(fullPath))
            throw new FileNotFoundException(null, fullPath);
        var isModrinth = string.Equals(Path.GetExtension(fullPath), ".mrpack", StringComparison.OrdinalIgnoreCase);
        var installation = new Installation
        {
            Name = Path.GetFileNameWithoutExtension(fullPath),
            Kind = isModrinth ? InstanceKind.Modpack : InstanceKind.Custom,
            PackManaged = isModrinth,
            SourceId = isModrinth ? "modrinth" : "local-archive"
        };
        var layout = new InstanceLayout(Settings.ManagedRoot);
        layout.Ensure(installation.Id);
        installation.ExternalDirectory = layout.GetInstanceDirectory(installation.Id);
        var started = DateTimeOffset.Now;
        try
        {
            if (isModrinth)
            {
                var importer = new ModrinthPackImporter();
                var manifest = await importer.InstallAsync(fullPath, installation.ExternalDirectory,
                    new Progress<double>(value => Progress = value), token);
                installation.Name = manifest.Name;
                installation.Version = manifest.MinecraftVersion;
                if (manifest.Loader is { } loaderType && manifest.LoaderVersion is { } loaderVersion)
                {
                    var loaders = await ModLoader.GetVersionsAsync(loaderType, manifest.MinecraftVersion, token);
                    var loader = loaders.FirstOrDefault(item => string.Equals(item.Version, loaderVersion,
                        StringComparison.OrdinalIgnoreCase) || item.Version.EndsWith(loaderVersion,
                        StringComparison.OrdinalIgnoreCase));
                    if (loader == null)
                        throw new InvalidDataException($"找不到整合包要求的 {loaderType} {loaderVersion}。请先更新加载器列表。");
                    var game = new GameLauncher(installation.ExternalDirectory, Settings.DownloadSource,
                        Settings.ParallelDownloads);
                    await game.InstallAsync(manifest.MinecraftVersion, installation.Launch, loader,
                        new Progress<double>(value => Progress = value), token);
                }
            }
            else
            {
                ModrinthPackImporter.ExtractZip(fullPath, installation.ExternalDirectory);
                installation.Version = new GameLauncher(installation.ExternalDirectory).GetLocalVersions()
                    .OrderByDescending(version => version.Id, StringComparer.OrdinalIgnoreCase)
                    .FirstOrDefault()?.Id;
            }
            Settings.Installations.Add(installation);
            WatchInstallation(installation);
            RefreshInstanceLibrary();
            SelectInstallation(installation);
            Settings.AddDownloadHistory($"导入 {installation.Name}", "已完成", started, fullPath);
            Settings.Save();
            Status = $"已导入实例「{installation.Name}」。";
        }
        catch (Exception ex)
        {
            Settings.AddDownloadHistory($"导入 {installation.Name}", "失败", started, ex.Message);
            throw;
        }
    });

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

    public async Task ChangeDirectoryAsync(string directory)
    {
        if (IsBusy) return;
        Settings.StorageMode = LauncherStorageMode.Custom;
        Settings.GameDirectory = Path.GetFullPath(directory);
        JavaPaths = [];
        LocalWorlds = [];
        SelectedWorld = null;
        LogText = "";
        OnPropertyChanged(nameof(GameDirectory));
        await LoadVersionsAsync(Settings.LocalOnly);
    }

    private LaunchOptions EffectiveLaunchOptions()
    {
        var launch = Current.Launch.Copy();
        if (Settings.StorageMode == LauncherStorageMode.ManagedInstances)
        {
            launch.WorkingDirectory = "";
            launch.IsolateVersions = false;
        }
        return launch;
    }

    private async Task ReloadStorageAsync()
    {
        if (IsBusy) return;
        await LoadVersionsAsync(Settings.LocalOnly);
        OnPropertyChanged(nameof(GameDirectory));
    }

    [RelayCommand]
    private Task RefreshAsync() => LoadVersionsAsync(false);

    [RelayCommand]
    private void Rescan()
    {
        if (IsBusy) return;
        try
        {
            var installed = Launcher.GetLocalVersions();
            _selecting = true;
            Versions.UpdateLocal(installed);
            SelectVersion();
            LoadArchives();
            Status = $"已找到 {installed.Count} 个本地版本。";
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    private void LoadArchives()
    {
        ArchivedVersions = new VersionArchive(GameDirectory).List();
        SelectedArchive = ArchivedVersions.FirstOrDefault();
    }

    private Task LoadVersionsAsync(bool localOnly) => RunAsync("正在获取版本列表…", async token =>
    {
        var versions = Launcher.GetLocalVersions();
        LoadArchives();
        _selecting = true;
        Versions.Replace(versions, Current.Version);
        SelectVersion();
        if (localOnly)
            Status = versions.Count == 0 ? "本地没有版本，可前往下载页刷新列表。" : $"已找到 {versions.Count} 个本地版本。";
        else
        {
            try
            {
                versions = await Launcher.GetVersionsAsync(token);
                _selecting = true;
                Versions.Replace(versions, Current.Version);
                SelectVersion();
                Status = $"已载入版本列表 · 本地 {versions.Count(v => v.IsLocal)} 个版本";
            }
            catch (Exception ex) when (!token.IsCancellationRequested)
            {
                Status = $"无法获取在线列表，可在下载页重试。{ErrorMessages.For(ex)}";
            }
        }
    });

    [RelayCommand]
    private Task QueryLoadersAsync() => RunAsync("正在查询可用的加载器…", async token =>
    {
        var version = GetCandidate();
        Versions.SetLoaders([]);
        var loaders = await ModLoader.GetVersionsAsync(Versions.LoaderType, version.Id, token);
        Versions.SetLoaders(loaders);
        Status = loaders.Count == 0 ? "没有兼容的加载器。" : $"找到 {loaders.Count} 个可用版本。";
    });

    [RelayCommand]
    private Task InstallAsync() => InstallVersionAsync(Versions.Candidate, null);

    [RelayCommand]
    private Task RepairAsync() => InstallVersionAsync(Versions.LocalSelection, null, repair: true);

    [RelayCommand]
    private void UseVersion()
    {
        if (IsBusy || Versions.LocalSelection is not { } version) return;
        Channel = 0;
        Versions.Select(version.Id);
        Page = Pages.Home;
        Status = $"已切换至 {version.Id}。";
    }

    [RelayCommand]
    private void ScanJava()
    {
        try
        {
            JavaPaths = JavaDiscovery.Find(GameDirectory).ToArray();
            Status = $"找到 {JavaPaths.Length} 个 Java 运行时。";
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    [RelayCommand]
    private Task InstallLoaderAsync() => Versions.SelectedLoader is { } loader
        ? InstallVersionAsync(Versions.Candidate, loader)
        : Task.CompletedTask;

    private Task InstallVersionAsync(GameVersion? version, ModLoader? loader, bool repair = false) => RunAsync(
        "正在检查游戏和 Java 文件…", async token =>
    {
        if (version == null) throw new InvalidOperationException("请先选择要安装的版本。");
        var started = DateTimeOffset.Now;
        var title = loader == null ? $"Minecraft {version.Id}" : $"{loader.Type} {version.Id}";
        var progress = new Progress<double>(value => Progress = value);
        try
        {
            var id = await Task.Run(() =>
                Launcher.InstallAsync(version.Id, EffectiveLaunchOptions(), loader, progress, token), token);
            if (repair)
            {
                Settings.AddDownloadHistory(title, "已检查", started, GameDirectory);
                Status = $"{id} 已检查并修复。";
                return;
            }
            if (loader != null || Versions.Selected?.Id != id)
                Channel = 0;
            Versions.LocalSearch = "";
            Versions.MarkInstalled(version.Id);
            if (id != version.Id)
                Versions.MarkInstalled(id);
            Page = Pages.Home;
            Settings.AddDownloadHistory(title, "已完成", started, GameDirectory);
            Status = $"{id} 已安装并设为当前版本。";
        }
        catch (Exception ex)
        {
            Settings.AddDownloadHistory(title, "失败", started, ex.Message);
            throw;
        }
    });

    private GameVersion GetCandidate() =>
        Versions.Candidate ?? throw new InvalidOperationException("请先选择要下载的版本。");

    [RelayCommand]
    private void RestoreVersion()
    {
        if (SelectedArchive == null || IsBusy) return;
        var id = SelectedArchive;
        try
        {
            new VersionArchive(GameDirectory).Restore(id);
            Rescan();
            Versions.LocalSearch = "";
            Versions.LocalSelection = Versions.Installed.FirstOrDefault(v => v.Id == id);
            Status = $"已恢复 {id}。";
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    public void ArchiveVersion(string id)
    {
        if (IsBusy || Versions.LocalSelection?.Id != id) return;
        try
        {
            new VersionArchive(GameDirectory).Archive(id);
            Rescan();
            Status = $"已归档 {id}，可在本地版本页恢复。";
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }
}
