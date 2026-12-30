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
    [ObservableProperty] public partial QuickPlay[] LocalWorlds { get; private set; } = [];
    [ObservableProperty] public partial QuickPlay? SelectedWorld { get; set; }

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
            var folder = new DirectoryInfo(Path.Combine(WorkingDirectory, "saves"));
            LocalWorlds = folder.Exists ? folder.EnumerateDirectories()
                .Where(dir => File.Exists(Path.Combine(dir.FullName, "level.dat")))
                .OrderByDescending(dir => dir.LastWriteTimeUtc)
                .Select(dir => new QuickPlay("singleplayer", dir.Name, dir.Name)).ToArray() : [];
            SelectedWorld = LocalWorlds.FirstOrDefault();
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
    }

    [RelayCommand]
    private Task BackupWorldAsync() => RunAsync("正在备份存档…", async token =>
    {
        var world = SelectedWorld ?? throw new InvalidOperationException("请先选择存档。");
        var directory = WorkingDirectory;
        var path = await Task.Run(() => WorldBackup.CreateAsync(directory, world, token), token);
        Status = $"已备份到 {path}";
    });

    [RelayCommand]
    private Task PlayWorldAsync() => SelectedWorld != null && Versions.Selected != null
        ? LaunchAsync(new RecentWorld(SelectedWorld, Versions.Selected.Id, false)) : Task.CompletedTask;

    public Task DownloadServerAsync(string file) => RunAsync("正在下载官方服务端…", async token =>
    {
        await ServerDownload.DownloadAsync(GetCandidate().Id, file, token, Settings.DownloadSource);
        Status = "服务端已保存并通过文件校验。";
    });
}
