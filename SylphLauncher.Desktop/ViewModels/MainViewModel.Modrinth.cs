using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    private readonly ModrinthCatalog _modrinth = new();

    [ObservableProperty] public partial string ModrinthSearch { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<ModrinthProject> ModrinthProjects { get; private set; } = [];
    [ObservableProperty] public partial ModrinthProject? SelectedModrinthProject { get; set; }
    [ObservableProperty] public partial IReadOnlyList<ModrinthVersion> ModrinthVersions { get; private set; } = [];
    [ObservableProperty] public partial ModrinthVersion? SelectedModrinthVersion { get; set; }

    [RelayCommand]
    private Task SearchModrinthAsync() => RunAsync("正在搜索 Modrinth…", async token =>
    {
        ModrinthVersions = [];
        SelectedModrinthVersion = null;
        ModrinthProjects = await _modrinth.SearchAsync(ModrinthSearch, token);
        SelectedModrinthProject = ModrinthProjects.FirstOrDefault();
        Status = ModrinthProjects.Count == 0 ? "没有找到匹配的 Modrinth 项目。" : $"找到 {ModrinthProjects.Count} 个项目。";
    });

    [RelayCommand]
    private Task QueryModrinthVersionsAsync() => RunAsync("正在查询资源版本…", async token =>
    {
        var project = SelectedModrinthProject ?? throw new InvalidOperationException("请先选择项目。");
        var game = GetCandidate();
        var loader = (Versions.SelectedLoader?.Type ?? Versions.LoaderType).ToString();
        ModrinthVersions = await _modrinth.GetVersionsAsync(project.Id, game.Id, loader, token);
        SelectedModrinthVersion = ModrinthVersions.FirstOrDefault();
        Status = ModrinthVersions.Count == 0 ? "没有兼容当前版本的文件。" : $"找到 {ModrinthVersions.Count} 个兼容版本。";
    });

    [RelayCommand]
    private Task InstallModrinthAsync() => RunAsync("正在安装 Modrinth 资源…", async token =>
    {
        if (Current.PackManaged)
            throw new InvalidOperationException("整合包实例仍由来源管理，请先解除整合包关联。");
        var version = SelectedModrinthVersion ?? throw new InvalidOperationException("请先查询并选择资源版本。");
        var started = DateTimeOffset.Now;
        try
        {
            var path = await _modrinth.InstallAsync(version, Path.Combine(WorkingDirectory, "mods"), token);
            ListMods();
            Settings.AddDownloadHistory($"Modrinth {version.VersionNumber}", "已完成", started, path);
            Status = $"已安装 {Path.GetFileName(path)}。";
        }
        catch (Exception ex)
        {
            Settings.AddDownloadHistory($"Modrinth {version.VersionNumber}", "失败", started, ex.Message);
            throw;
        }
    });
}
