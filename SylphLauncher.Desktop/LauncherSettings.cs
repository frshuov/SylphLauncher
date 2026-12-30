using System;
using System.Collections.Generic;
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

    private string? _gameDirectory;
    private bool _explicitGameDirectory;
    private HashSet<string> _knownOfficialProfiles = [];
    public string GameDirectory
    {
        get => _gameDirectory ?? OfficialDirectory;
        set
        {
            _gameDirectory = value;
            _explicitGameDirectory = true;
            OnPropertyChanged();
        }
    }
    public string OfficialDirectory { get; set; } = LauncherPaths.FindOfficialDirectory()
        ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft");
    [ObservableProperty] public partial string ManagedRoot { get; set; } = LauncherPaths.DefaultManagedRoot;
    [ObservableProperty] public partial LauncherStorageMode StorageMode { get; set; } = LauncherPaths.FindOfficialDirectory() != null
        ? LauncherStorageMode.OfficialCompatible : LauncherStorageMode.ManagedInstances;
    [ObservableProperty] public partial DownloadSource DownloadSource { get; set; }
    public int ParallelDownloads { get; set; } = 8;
    public LaunchOptions DefaultLaunch { get; set; } = new();
    public string ClientId { get; set; } = "";
    public string? AccountId { get; set; }
    public ObservableCollection<SavedSkin> Skins { get; set; } = [];
    public ObservableCollection<DownloadHistoryEntry> DownloadHistory { get; set; } = [];
    [ObservableProperty] public partial bool LocalOnly { get; set; }
    [ObservableProperty] public partial bool EnableQuickPlay { get; set; } = true;
    public bool MinimizeOnLaunch { get; set; }
    public bool OpenLogOnLaunch { get; set; }
    public Guid SelectedId { get; set; }
    public ObservableCollection<Installation> Installations { get; set; } = [new() { Channel = 1 }];

    public void AddDownloadHistory(string title, string status, DateTimeOffset started, string? detail = null)
    {
        DownloadHistory.Insert(0, new DownloadHistoryEntry(title, status, started, DateTimeOffset.Now, detail));
        while (DownloadHistory.Count > 100)
            DownloadHistory.RemoveAt(DownloadHistory.Count - 1);
    }

    public string GetGameDirectory(Guid installationId, LaunchOptions launch)
    {
        if (StorageMode == LauncherStorageMode.ManagedInstances)
        {
            var layout = new InstanceLayout(ManagedRoot);
            layout.Ensure(installationId);
            return layout.GetInstanceDirectory(installationId);
        }
        if (StorageMode == LauncherStorageMode.Custom || _explicitGameDirectory)
            return Path.GetFullPath(GameDirectory);
        if (!string.IsNullOrWhiteSpace(launch.WorkingDirectory) &&
            Path.IsPathFullyQualified(launch.WorkingDirectory))
            return Path.GetFullPath(launch.WorkingDirectory);
        return Path.GetFullPath(OfficialDirectory);
    }

    public string GetGameDirectory(Installation installation)
    {
        if (!string.IsNullOrWhiteSpace(installation.ExternalDirectory) &&
            Path.IsPathFullyQualified(installation.ExternalDirectory))
            return Path.GetFullPath(installation.ExternalDirectory);
        return GetGameDirectory(installation.Id, installation.Launch);
    }

    public static LauncherSettings Load()
    {
        if (File.Exists(SettingsPath))
            return Parse(File.ReadAllText(SettingsPath));
        var settings = new LauncherSettings();
        settings.ImportOfficialProfiles();
        return settings;
    }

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
        if (!root.TryGetProperty(nameof(StorageMode), out _) &&
            root.TryGetProperty(nameof(GameDirectory), out _))
            settings.StorageMode = LauncherStorageMode.Custom;
        var legacyDirectory = Path.Combine(Root, ".minecraft");
        if (!root.TryGetProperty(nameof(StorageMode), out _) &&
            string.Equals(Path.GetFullPath(settings.GameDirectory), Path.GetFullPath(legacyDirectory),
                OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal) &&
            LauncherPaths.FindOfficialDirectory() is { } official)
        {
            settings.StorageMode = LauncherStorageMode.OfficialCompatible;
            settings.OfficialDirectory = official;
            settings._gameDirectory = null;
            settings._explicitGameDirectory = false;
        }
        if (settings.StorageMode == LauncherStorageMode.OfficialCompatible)
        {
            settings._gameDirectory = null;
            settings._explicitGameDirectory = false;
        }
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
        settings._knownOfficialProfiles = settings.Installations
            .Where(profile => profile.OfficialProfileId != null)
            .Select(profile => profile.OfficialProfileId!)
            .ToHashSet();
        return settings;
    }

    public void Save()
    {
        Directory.CreateDirectory(Root);
        if (StorageMode == LauncherStorageMode.OfficialCompatible)
            OfficialLauncherProfile.Synchronize(OfficialDirectory, Installations
                .Where(profile => profile.OfficialProfileId != null)
                .Select(ToOfficialProfile), _knownOfficialProfiles.Except(
                    Installations.Where(profile => profile.OfficialProfileId != null)
                        .Select(profile => profile.OfficialProfileId!)));
        _knownOfficialProfiles = Installations.Where(profile => profile.OfficialProfileId != null)
            .Select(profile => profile.OfficialProfileId!).ToHashSet();
        var temp = SettingsPath + ".tmp";
        File.WriteAllText(temp, JsonSerializer.Serialize(this, JsonOptions));
        File.Move(temp, SettingsPath, overwrite: true);
    }

    public void ImportOfficialProfiles()
    {
        if (StorageMode != LauncherStorageMode.OfficialCompatible || Installations.Any(i => i.OfficialProfileId != null))
            return;
        var imported = OfficialLauncherProfile.Read(OfficialDirectory).Select(profile => new Installation
        {
            Id = StableId(profile.Id),
            OfficialProfileId = profile.Id,
            Name = profile.Name,
            Version = profile.LastVersionId,
            Channel = profile.Type switch { "latest-release" => 1, "latest-snapshot" => 2, _ => 0 },
            Launch = new LaunchOptions
            {
                WorkingDirectory = profile.GameDirectory ?? "",
                JavaPath = NormalizeJavaPath(profile.JavaDirectory),
                JvmArguments = profile.JavaArguments ?? "",
                Width = profile.Width ?? 1280,
                Height = profile.Height ?? 720
            },
            LastPlayed = profile.LastUsed
        }).ToList();
        if (imported.Count > 0)
        {
            Installations = new ObservableCollection<Installation>(imported);
            _knownOfficialProfiles = imported.Select(profile => profile.OfficialProfileId!).ToHashSet();
        }
    }

    private OfficialLauncherProfile ToOfficialProfile(Installation profile) => new(
        profile.OfficialProfileId!, profile.Name,
        profile.Channel switch { 1 => "latest-release", 2 => "latest-snapshot", _ => "custom" },
        profile.Version,
        string.IsNullOrWhiteSpace(profile.Launch.WorkingDirectory) ? null : profile.Launch.WorkingDirectory,
        string.IsNullOrWhiteSpace(profile.Launch.JavaPath) ? null : OfficialJavaDirectory(profile.Launch.JavaPath),
        string.IsNullOrWhiteSpace(profile.Launch.JvmArguments) ? null : profile.Launch.JvmArguments,
        profile.Launch.Width, profile.Launch.Height, null, null, profile.LastPlayed);

    private static Guid StableId(string value)
    {
        var hash = System.Security.Cryptography.MD5.HashData(
            System.Text.Encoding.UTF8.GetBytes("Sylph:" + value));
        return new Guid(hash);
    }

    private static string NormalizeJavaPath(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return "";
        if (File.Exists(value))
            return value;
        var executable = OperatingSystem.IsWindows() ? "java.exe" : "java";
        var candidate = Path.Combine(value, "bin", executable);
        return File.Exists(candidate) ? candidate : value;
    }

    private static string OfficialJavaDirectory(string path)
    {
        var executable = OperatingSystem.IsWindows() ? "java.exe" : "java";
        var file = Path.GetFileName(path);
        var bin = Path.GetFileName(Path.GetDirectoryName(path));
        return string.Equals(file, executable, StringComparison.OrdinalIgnoreCase) &&
               string.Equals(bin, "bin", StringComparison.OrdinalIgnoreCase)
            ? Path.GetFullPath(Path.Combine(Path.GetDirectoryName(path)!, ".."))
            : path;
    }
}
