using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using SylphLauncher.Core;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop;

public sealed partial class LauncherSettings : ObservableObject
{
    public static string Root { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SylphLauncher");
    private static readonly string SettingsPath = Path.Combine(Root, "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        RespectNullableAnnotations = true
    };

    public string GameDirectory { get; set; } = Path.Combine(Root, ".minecraft");
    [ObservableProperty] public partial DownloadSource DownloadSource { get; set; }
    public int ParallelDownloads { get; set; } = 8;
    public string ClientId { get; set; } = "";
    public string? AccountId { get; set; }
    public ObservableCollection<SavedSkin> Skins { get; set; } = [];
    [ObservableProperty] public partial bool LocalOnly { get; set; }
    [ObservableProperty] public partial bool EnableQuickPlay { get; set; } = true;
    public bool MinimizeOnLaunch { get; set; }
    public bool OpenLogOnLaunch { get; set; }
    public Guid SelectedId { get; set; }
    public ObservableCollection<Installation> Installations { get; set; } = [new() { Channel = 1 }];

    public static LauncherSettings Load() =>
        File.Exists(SettingsPath) ? Parse(File.ReadAllText(SettingsPath)) : new();

    public static LauncherSettings Parse(string json)
    {
        var settings = JsonSerializer.Deserialize<LauncherSettings>(json, JsonOptions);
        if (settings == null || !Path.IsPathFullyQualified(settings.GameDirectory))
            throw new InvalidDataException("设置中的游戏目录无效。");
        if (!Enum.IsDefined(settings.DownloadSource))
            settings.DownloadSource = DownloadSource.Official;
        settings.ParallelDownloads = Math.Clamp(settings.ParallelDownloads, 1, 32);

        using var document = JsonDocument.Parse(json);
        var root = document.RootElement;
        if (!root.TryGetProperty("Installations", out _) && root.TryGetProperty("Launch", out var old))
        {
            settings.Installations = [new Installation
            {
                Version = root.TryGetProperty("Version", out var version) ? version.GetString() : null,
                Launch = old.Deserialize<LaunchOptions>(JsonOptions) ?? new()
            }];
        }

        if (settings.Installations.Count == 0 || settings.Installations.Any(i => i == null || i.Channel is < 0 or > 2) ||
            settings.Installations.DistinctBy(i => i.Id).Count() != settings.Installations.Count)
            throw new InvalidDataException("安装配置无效。");
        return settings;
    }

    public void Save()
    {
        Directory.CreateDirectory(Root);
        var temp = SettingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(temp, SettingsPath, overwrite: true);
    }
}
