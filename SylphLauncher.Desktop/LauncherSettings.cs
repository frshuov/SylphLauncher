using System;
using System.IO;
using System.Text.Json;
using CommunityToolkit.Mvvm.ComponentModel;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop;

public sealed partial class LauncherSettings : ObservableObject
{
    private static readonly string Root = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SylphLauncher");
    private static readonly string SettingsPath = Path.Combine(Root, "settings.json");
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        RespectNullableAnnotations = true
    };

    public string GameDirectory { get; set; } = Path.Combine(Root, ".minecraft");
    public string? Version { get; set; }
    public string PlayerName { get; set; } = "Steve";
    public string ClientId { get; set; } = "";
    [ObservableProperty] public partial bool LocalOnly { get; set; }
    public LaunchOptions Launch { get; set; } = new();

    public static LauncherSettings Load()
    {
        if (!File.Exists(SettingsPath))
            return new LauncherSettings();

        var settings = JsonSerializer.Deserialize<LauncherSettings>(File.ReadAllText(SettingsPath), JsonOptions);
        if (settings == null || !Path.IsPathFullyQualified(settings.GameDirectory))
            throw new InvalidDataException("启动器设置中的游戏目录无效。");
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
