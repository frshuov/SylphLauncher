using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel(GameLauncher launcher) : ViewModelBase
{
    [ObservableProperty] public partial string PlayerName { get; set; } = "Steve";
    [ObservableProperty] public partial IReadOnlyList<string> Releases { get; private set; } = [];
    [ObservableProperty] public partial string Status { get; private set; } = "";
    [ObservableProperty] public partial bool IsPreparing { get; private set; }
    [ObservableProperty] public partial double Progress { get; private set; }

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(LaunchCommand))]
    public partial string? SelectedVersion { get; set; }

    [RelayCommand]
    private async Task LoadReleasesAsync()
    {
        Status = "正在获取版本列表…";
        try
        {
            var previous = SelectedVersion;
            Releases = await launcher.GetReleasesAsync();
            SelectedVersion = Releases.Contains(previous) ? previous : Releases.FirstOrDefault();
            Status = SelectedVersion is null ? "没有可用的正式版，请刷新重试。" : "首次启动会自动下载游戏和 Java。";
        }
        catch (Exception ex)
        {
            Status = $"获取版本失败，请刷新重试。{ex.Message}";
        }
    }

    private bool CanLaunch() => SelectedVersion is not null;

    [RelayCommand(CanExecute = nameof(CanLaunch), IncludeCancelCommand = true)]
    private async Task LaunchAsync(CancellationToken cancellationToken)
    {
        if (SelectedVersion is not { } version)
            return;

        try
        {
            var player = new OfflinePlayer(PlayerName.Trim());
            IsPreparing = true;
            Progress = 0;
            Status = "正在检查并下载游戏文件…";
            var progress = new Progress<double>(value => Progress = value);
            using var game = await launcher.LaunchAsync(version, player, progress, cancellationToken);
            IsPreparing = false;
            Status = $"Minecraft {version} 正在运行";
            await game.WaitForExitAsync();
            Status = game.ExitCode == 0 ? "游戏已退出。" : $"游戏异常退出，退出码 {game.ExitCode}。";
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            Status = "已取消启动。";
        }
        catch (Exception ex)
        {
            Status = $"启动失败。{ex.Message}";
        }
        finally
        {
            IsPreparing = false;
        }
    }
}
