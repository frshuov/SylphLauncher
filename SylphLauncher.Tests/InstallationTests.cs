using CmlLib.Core;
using CmlLib.Core.ProcessBuilder;
using SylphLauncher.Core;
using SylphLauncher.Desktop;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Tests;

public sealed class InstallationTests
{
    [Fact]
    public void SearchAndFiltersDoNotChangeLaunchSelection()
    {
        var model = new MainViewModel(new LauncherSettings());
        var versions = model.Versions;
        versions.Replace([
            new GameVersion("1.20", VersionKind.Release, true, LatestRelease: true),
            new GameVersion("1.2", VersionKind.Release, false),
            new GameVersion("snapshot", VersionKind.Snapshot, false),
            new GameVersion("fabric-loader", VersionKind.Custom, true)
        ], "1.20");
        versions.Search = "1.2";
        Assert.Equal("1.2", versions.Candidate?.Id);
        versions.Search = "";
        versions.Filter = VersionListViewModel.Snapshots;
        Assert.Equal("snapshot", versions.Candidate?.Id);
        versions.LocalSearch = "fab";
        Assert.Equal("fabric-loader", versions.LocalSelection?.Id);
        Assert.Equal("1.20", model.Current.Version);
        Assert.Equal(1, model.Channel);
        model.UseVersionCommand.Execute(null);
        Assert.Equal("fabric-loader", model.Current.Version);
        Assert.Equal(0, model.Channel);
        Assert.Equal(Pages.Home, model.Page);
    }

    [Fact]
    public void JavaDiscoveryIncludesLauncherManagedRuntimes()
    {
        var root = Directory.CreateTempSubdirectory("sylph-java-");
        try
        {
            var bin = root.CreateSubdirectory("runtime/platform/java-runtime-gamma/bin");
            var java = Path.Combine(bin.FullName, OperatingSystem.IsWindows() ? "java.exe" : "java");
            File.WriteAllText(java, "");
            Assert.Contains(java, JavaDiscovery.Find(root.FullName));
        }
        finally { root.Delete(true); }
    }

    [Fact]
    public void MigrateSingleInstallation()
    {
        var json = """{"Version":"1.20.4","Launch":{"MaximumMemoryMb":8192,"IsolateVersions":true}}""";
        var settings = LauncherSettings.Parse(json);
        var profile = Assert.Single(settings.Installations);
        Assert.Equal("1.20.4", profile.Version);
        Assert.Equal(8192, profile.Launch.MaximumMemoryMb);
        Assert.True(profile.Launch.IsolateVersions);
        Assert.Equal(0, profile.Channel);
    }

    [Fact]
    public void SelectionUsesTheVersionManifestAndCopiesAreIndependent()
    {
        var model = new MainViewModel(new LauncherSettings());
        model.Versions.Replace([
            new GameVersion("test", VersionKind.Snapshot, false, LatestSnapshot: true),
            new GameVersion("new", VersionKind.Release, true, LatestRelease: true),
            new GameVersion("old", VersionKind.Release, true)
        ], "new");
        var source = model.Current;
        model.NewInstallationCommand.Execute("copy");
        Assert.NotEqual(source.Id, model.Current.Id);
        model.Current.Launch.MaximumMemoryMb = 2048;
        model.Channel = 2;
        Assert.Equal("test", model.Versions.Selected?.Id);
        model.Versions.Select("old");
        Assert.Equal(0, model.Channel);
        model.SelectInstallation(source);
        Assert.Equal(4096, model.Current.Launch.MaximumMemoryMb);
        Assert.Equal("new", model.Versions.Selected?.Id);
    }

    [Fact]
    public void GameDirectoryDoesNotMoveSharedLibraries()
    {
        var root = Path.GetFullPath("game");
        var launcher = new GameLauncher(root);
        var options = new LaunchOptions { IsolateVersions = true };
        Assert.Equal(Path.Combine(root, "instances", "1.21"), launcher.GetWorkingDirectory("1.21", options));
        options.WorkingDirectory = "worlds";
        var paths = new MinecraftPath(root) { BasePath = launcher.GetWorkingDirectory("1.21", options) };
        Assert.Equal(Path.Combine(root, "worlds"), paths.BasePath);
        Assert.Equal(new MinecraftPath(root).Library, paths.Library);
        var error = Assert.Throws<LauncherException>(() => launcher.GetWorkingDirectory("..", options));
        Assert.Equal(LauncherError.InvalidVersion, error.Code);
    }

    [Fact]
    public void MissingJavaRetainsTheSelectedPath()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "java");
        var options = new LaunchOptions { JavaPath = path };
        var error = Assert.Throws<LauncherException>(() => options.GetJavaPath());
        Assert.Equal(LauncherError.SelectedJavaNotFound, error.Code);
        Assert.Equal(path, Assert.IsType<FileNotFoundException>(error.InnerException).FileName);
    }

    [Fact]
    public void PinSurvivesReplayAndHistoryLimit()
    {
        var profile = new Installation();
        var world = new QuickPlay("singleplayer", "world", "世界");
        profile.Remember(world, "1.20");
        profile.Recent[0] = profile.Recent[0] with { Pinned = true };
        for (int i = 0; i < 8; i++)
            profile.Remember(new QuickPlay("realms", (i + 1).ToString(), "Realm"), "1.21");
        Assert.Equal(6, profile.Recent.Count);
        profile.Remember(world, "1.21");
        Assert.True(profile.Recent[0].Pinned);
        Assert.Equal("1.21", profile.Recent[0].Version);
        Assert.Single(profile.Recent, i => i.World == world);
    }

    [Theory]
    [InlineData("singleplayer", "../demo")]
    [InlineData("singleplayer", "a\\..\\x")]
    [InlineData("multiplayer", "user@localhost")]
    [InlineData("multiplayer", "example.org:65536")]
    [InlineData("realms", "-1")]
    [InlineData("other", "123")]
    public void RejectInvalidWorlds(string type, string id) =>
        Assert.False(new QuickPlay(type, id, "World").IsValid());

    [Fact]
    public void ReadLastWorldFromJavaLog()
    {
        var path = Path.GetTempFileName();
        try
        {
            File.WriteAllText(path, """[{"name":"Test","type":"singleplayer","id":"My Save","gamemode":"creative"}]""");
            var item = QuickPlay.ReadLog(path);
            Assert.Equal(new QuickPlay("singleplayer", "My Save", "Test"), item);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ServerWithNoPortUsesGameDefault()
    {
        var launch = new MLaunchOption();
        new QuickPlay("multiplayer", "play.example.com", "Server").Apply(launch);
        Assert.Equal(25565, launch.ServerPort);
    }

    [Fact]
    public void QuickPlayOverridesDefaultServer()
    {
        var launch = new MLaunchOption { ServerIp = "example.com" };
        new QuickPlay("singleplayer", "My World", "My World").Apply(launch);
        Assert.Null(launch.ServerIp);
        Assert.Equal("My World", launch.QuickPlaySingleplayer);
        var online = new MLaunchOption();
        new QuickPlay("multiplayer", "example.org:25566", "Server").Apply(online);
        Assert.Equal("example.org", online.ServerIp);
        Assert.Equal(25566, online.ServerPort);
    }
}
