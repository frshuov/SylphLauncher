using System.Text.Json;
using SylphLauncher.Core;
using SylphLauncher.Desktop;

namespace SylphLauncher.Tests;

public sealed class StorageTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sylph-storage-");

    public void Dispose() => _root.Delete(true);

    [Fact]
    public void OfficialProfileReaderPreservesLauncherFieldsAndMapsSettings()
    {
        var json = """
        {
          "version": 3,
          "authenticationDatabase": {"keep": {"accessToken": "secret"}},
          "profiles": {
            "latest": {"name": "最新", "type": "latest-release", "lastVersionId": "1.21.1",
              "javaDir": "C:/Java/bin/java.exe", "javaArgs": "-Xmx4G",
              "resolution": {"width": 1600, "height": 900}},
            "custom": {"name": "自定义", "type": "custom", "lastVersionId": "1.20.1",
              "gameDir": "C:/Minecraft/custom"}
          }
        }
        """;
        File.WriteAllText(Path.Combine(_root.FullName, "launcher_profiles.json"), json);
        var profiles = OfficialLauncherProfile.Read(_root.FullName);
        Assert.Equal(2, profiles.Count);
        var latest = Assert.Single(profiles, profile => profile.Id == "latest");
        Assert.Equal("1.21.1", latest.LastVersionId);
        Assert.Equal(1600, latest.Width);
        Assert.Equal("C:/Java/bin/java.exe", latest.JavaDirectory);

        var settings = new LauncherSettings
        {
            OfficialDirectory = _root.FullName,
            StorageMode = LauncherStorageMode.OfficialCompatible,
            Installations = []
        };
        settings.ImportOfficialProfiles();
        Assert.Equal(2, settings.Installations.Count);
        Assert.Contains(settings.Installations, installation => installation.Channel == 1);
        Assert.Equal(Path.GetFullPath("C:/Minecraft/custom"), settings.GetGameDirectory(
            settings.Installations.Single(item => item.Name == "自定义").Id,
            settings.Installations.Single(item => item.Name == "自定义").Launch));
    }

    [Fact]
    public void OfficialSynchronizationDoesNotOverwriteAuthenticationDatabase()
    {
        File.WriteAllText(Path.Combine(_root.FullName, "launcher_profiles.json"), """
        {"version":3,"authenticationDatabase":{"keep":{"accessToken":"secret"}},
         "profiles":{"old":{"name":"旧","type":"custom","lastVersionId":"1.20.1"}}}
        """);
        OfficialLauncherProfile.Synchronize(_root.FullName, [
            new OfficialLauncherProfile("old", "新名字", "custom", "1.21.1", null, null, null, 1280, 720, null, null, null),
            new OfficialLauncherProfile("new", "新配置", "custom", "1.20.1", null, null, null, null, null, null, null, null)
        ]);
        using var document = JsonDocument.Parse(File.ReadAllText(Path.Combine(_root.FullName, "launcher_profiles.json")));
        Assert.Equal("secret", document.RootElement.GetProperty("authenticationDatabase")
            .GetProperty("keep").GetProperty("accessToken").GetString());
        Assert.Equal("新名字", document.RootElement.GetProperty("profiles").GetProperty("old").GetProperty("name").GetString());
        Assert.Equal("新配置", document.RootElement.GetProperty("profiles").GetProperty("new").GetProperty("name").GetString());
        OfficialLauncherProfile.Synchronize(_root.FullName, [new OfficialLauncherProfile(
            "new", "新配置", "custom", "1.20.1", null, null, null, null, null, null, null, null)], ["old"]);
        using var removed = JsonDocument.Parse(File.ReadAllText(Path.Combine(_root.FullName, "launcher_profiles.json")));
        Assert.False(removed.RootElement.GetProperty("profiles").TryGetProperty("old", out _));
    }

    [Fact]
    public void ManagedInstancesHaveSeparateRootsAndNoSharedWorkingDirectory()
    {
        var settings = new LauncherSettings
        {
            StorageMode = LauncherStorageMode.ManagedInstances,
            ManagedRoot = _root.FullName,
            Installations = [new Installation(), new Installation()]
        };
        var first = settings.GetGameDirectory(settings.Installations[0].Id, new LaunchOptions { WorkingDirectory = "ignored" });
        var second = settings.GetGameDirectory(settings.Installations[1].Id, new LaunchOptions());
        Assert.NotEqual(first, second);
        Assert.EndsWith(Path.Combine("minecraft"), first);
        Assert.True(Directory.Exists(Path.Combine(first, "mods")));
        Assert.True(Directory.Exists(Path.Combine(second, "saves")));
        Assert.Equal(first, new GameLauncher(first).GetWorkingDirectory("1.21", new LaunchOptions()));
    }

    [Fact]
    public void ExplicitGameDirectoryUsesCustomModeWithoutTouchingOfficialPath()
    {
        var settings = new LauncherSettings { GameDirectory = _root.FullName };
        var installation = new Installation();
        Assert.Equal(Path.GetFullPath(_root.FullName),
            settings.GetGameDirectory(installation.Id, installation.Launch));
    }

    [Fact]
    public void NewSettingsPreferDetectedOfficialDirectory()
    {
        var official = LauncherPaths.FindOfficialDirectory();
        var settings = new LauncherSettings();
        if (official == null)
            Assert.Equal(LauncherStorageMode.ManagedInstances, settings.StorageMode);
        else
        {
            Assert.Equal(LauncherStorageMode.OfficialCompatible, settings.StorageMode);
            Assert.Equal(Path.GetFullPath(official), Path.GetFullPath(settings.GameDirectory));
        }
    }

    [Fact]
    public void DetectedOfficialProfilesCanBeImported()
    {
        var official = LauncherPaths.FindOfficialDirectory();
        if (official == null || !File.Exists(Path.Combine(official, "launcher_profiles.json")))
            return;
        var settings = new LauncherSettings
        {
            OfficialDirectory = official,
            StorageMode = LauncherStorageMode.OfficialCompatible,
            Installations = []
        };
        settings.ImportOfficialProfiles();
        Assert.NotEmpty(settings.Installations);
        Assert.All(settings.Installations, item => Assert.NotNull(item.OfficialProfileId));
    }

    [Fact]
    public void OfficialProfileRoundTripKeepsNonProfileJson()
    {
        var profile = new OfficialLauncherProfile("profile", "测试", "custom", "1.20.1",
            null, null, "-Xmx2G", 1280, 720, null, null, null);
        OfficialLauncherProfile.Synchronize(_root.FullName, [profile]);
        var read = Assert.Single(OfficialLauncherProfile.Read(_root.FullName));
        Assert.Equal(profile.Id, read.Id);
        Assert.Equal(profile.JavaArguments, read.JavaArguments);
        Assert.Equal(profile.Width, read.Width);

        OfficialLauncherProfile.Synchronize(_root.FullName,
            [profile with { Id = "new-profile", Name = "New" }], [profile.Id]);
        using var removed = JsonDocument.Parse(File.ReadAllText(Path.Combine(_root.FullName, "launcher_profiles.json")));
        Assert.False(removed.RootElement.GetProperty("profiles").TryGetProperty(profile.Id, out _));
        Assert.True(removed.RootElement.GetProperty("profiles").TryGetProperty("new-profile", out _));
    }

    [Fact]
    public void SavedOfficialSettingsUseEachProfileGameDirectoryAfterReload()
    {
        var profileDirectory = Path.Combine(_root.FullName, "profile");
        var json = JsonSerializer.Serialize(new
        {
            StorageMode = 0,
            GameDirectory = _root.FullName,
            OfficialDirectory = _root.FullName,
            Installations = new[]
            {
                new
                {
                    Id = Guid.Parse("00000000-0000-0000-0000-000000000001"),
                    Name = "profile",
                    Version = "1.20.1",
                    Channel = 0,
                    Launch = new { WorkingDirectory = profileDirectory }
                }
            }
        });
        var settings = LauncherSettings.Parse(json);
        Assert.Equal(Path.GetFullPath(Path.Combine(_root.FullName, "profile")),
            settings.GetGameDirectory(settings.Installations[0].Id, settings.Installations[0].Launch));
    }
}
