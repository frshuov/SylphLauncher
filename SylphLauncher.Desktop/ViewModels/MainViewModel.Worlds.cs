using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    [ObservableProperty] public partial Realm[] Realms { get; private set; } = [];
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanLeaveRealm))]
    public partial Realm? SelectedRealm { get; set; }
    public bool CanLeaveRealm => Account?.Profile is { } player && SelectedRealm?.CanLeave(player) == true;
    [ObservableProperty] public partial LocalWorldEntry[] LocalWorlds { get; private set; } = [];
    [ObservableProperty] public partial LocalWorldEntry? SelectedWorld { get; set; }
    [ObservableProperty] public partial BackupArchive[] Backups { get; private set; } = [];
    [ObservableProperty] public partial BackupArchive? SelectedBackup { get; set; }

    [RelayCommand]
    private Task LoadRealmsAsync() => RunAsync("正在读取 Realms…", async token =>
    {
        var player = await GetPlayerAsync(token);
        var release = Versions.Latest(1) ?? throw new InvalidOperationException("请先刷新版本列表。");
        Realms = await player.GetRealmsAsync(release, token);
        SelectedRealm = Realms.FirstOrDefault();
        Status = Realms.Length == 0 ? "该账号尚未加入 Realm。" : $"已载入 {Realms.Length} 个 Realm。";
    });

    [RelayCommand]
    private Task JoinRealmAsync()
    {
        if (SelectedRealm is not { CanJoin: true } realm || Versions.Latest(1) is not { } release)
        {
            Status = "请刷新列表并选择一个开放的 Realm。";
            return Task.CompletedTask;
        }
        return LaunchAsync(new RecentWorld(new QuickPlay("realms", realm.Id.ToString(), realm.Name), release, false));
    }

    public Task LeaveRealmAsync(Realm realm) => RunAsync("正在退出 Realm…", async token =>
    {
        if (SelectedRealm != realm || !CanLeaveRealm || Account == null || Versions.Latest(1) is not { } release)
            throw new InvalidOperationException("请重新获取 Realm 列表。");
        await Account.LeaveRealmAsync(release, realm, token);
        Realms = Realms.Where(item => item.Id != realm.Id).ToArray();
        SelectedRealm = Realms.FirstOrDefault();
        foreach (var profile in Settings.Installations)
            profile.Recent.RemoveAll(entry => entry.World.Type == "realms" && entry.World.Id == realm.Id.ToString());
        OnPropertyChanged(nameof(Recent));
        Status = "已退出 Realm。";
    });

    [RelayCommand]
    private void RealmWebsite(string page)
    {
        var url = page == "manage" ? "https://www.minecraft.net/msaprofile/myrealms" : "https://www.minecraft.net/realms";
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Status = ex.Message; }
    }

    [RelayCommand]
    private void ListWorlds()
    {
        try
        {
            LocalWorlds = Settings.Installations.SelectMany(instance =>
            {
                var folder = new DirectoryInfo(Path.Combine(Settings.GetGameDirectory(instance), "saves"));
                return folder.Exists ? folder.EnumerateDirectories()
                    .Where(dir => File.Exists(Path.Combine(dir.FullName, "level.dat")))
                    .Select(dir => new LocalWorldEntry(dir.Name, dir.FullName, instance.Name, instance.Id)) : [];
            }).OrderByDescending(world => Directory.GetLastWriteTimeUtc(world.Directory)).ToArray();
            SelectedWorld = LocalWorlds.FirstOrDefault();
            Backups = WorldBackup.List(Settings.GetGameDirectory(Current));
            SelectedBackup = Backups.FirstOrDefault();
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    [RelayCommand]
    private Task BackupWorldAsync() => RunAsync("正在备份存档…", async token =>
    {
        var world = SelectedWorld ?? throw new InvalidOperationException("请先选择存档。");
        var directory = Settings.GetGameDirectory(Settings.Installations.First(instance => instance.Id == world.InstanceId));
        var path = await Task.Run(() => WorldBackup.CreateAsync(directory, world.QuickPlay, token), token);
        Backups = WorldBackup.List(directory);
        SelectedBackup = Backups.FirstOrDefault();
        Status = $"已备份到 {path}";
    });

    [RelayCommand]
    private Task RestoreBackupAsync() => RunAsync("正在恢复存档备份…", async token =>
    {
        var world = SelectedWorld ?? throw new InvalidOperationException("请先选择存档。");
        var backup = SelectedBackup ?? throw new InvalidOperationException("请先选择备份。");
        var instance = Settings.Installations.First(item => item.Id == world.InstanceId);
        await WorldBackup.RestoreAsync(Settings.GetGameDirectory(instance), backup, world.Name, token);
        ListWorlds();
        Backups = WorldBackup.List(Settings.GetGameDirectory(instance));
        SelectedBackup = Backups.FirstOrDefault(item => item.FullPath == backup.FullPath) ?? Backups.FirstOrDefault();
        Status = $"已恢复备份「{backup.Name}」。";
    });

    [RelayCommand]
    private Task PlayWorldAsync() => SelectedWorld != null && Versions.Selected != null
        ? PlaySelectedWorldAsync() : Task.CompletedTask;

    private Task PlaySelectedWorldAsync()
    {
        var world = SelectedWorld!;
        var instance = Settings.Installations.First(item => item.Id == world.InstanceId);
        SelectInstallation(instance);
        return LaunchAsync(new RecentWorld(world.QuickPlay, Versions.Selected!.Id, false));
    }

    [RelayCommand]
    private void DeleteWorld()
    {
        if (SelectedWorld is not { } world) return;
        try
        {
            Directory.Delete(world.Directory, true);
            ListWorlds();
            Status = $"已删除存档「{world.Name}」。";
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    public void OpenWorldDirectory(LocalWorldEntry world)
    {
        try
        {
            Process.Start(new ProcessStartInfo(world.Directory) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    public Task DownloadServerAsync(string file) => RunAsync("正在下载官方服务端…", async token =>
    {
        var started = DateTimeOffset.Now;
        try
        {
            await ServerDownload.DownloadAsync(GetCandidate().Id, file, token, Settings.DownloadSource);
            Settings.AddDownloadHistory($"Minecraft 服务端 {GetCandidate().Id}", "已完成", started, file);
            Status = "服务端已保存并通过文件校验。";
        }
        catch (Exception ex)
        {
            Settings.AddDownloadHistory($"Minecraft 服务端 {GetCandidate().Id}", "失败", started, ex.Message);
            throw;
        }
    });
}
