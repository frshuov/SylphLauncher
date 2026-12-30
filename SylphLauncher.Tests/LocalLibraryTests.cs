using System.IO.Compression;
using SylphLauncher.Core;
using SylphLauncher.Desktop;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Tests;

public sealed class LocalLibraryTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sylph-library-");

    public void Dispose() => _root.Delete(true);

    [Fact]
    public async Task BrowseWithoutAccountAndPickAStoredVersion()
    {
        var model = new MainViewModel(new LauncherSettings { GameDirectory = _root.FullName, LocalOnly = true });
        await model.InitializeAsync();
        await model.PlayCommand.ExecuteAsync(null);
        Assert.Equal(Pages.Downloads, model.Page);

        var versions = _root.CreateSubdirectory("versions/1.20.1");
        File.WriteAllText(Path.Combine(versions.FullName, "1.20.1.json"), """{"id":"1.20.1"}""");
        model.RescanCommand.Execute(null);
        model.UseVersionCommand.Execute(null);
        Assert.Equal("1.20.1", model.Current.Version);
        Assert.True(model.Versions.Selected?.IsLocal);
        await model.PlayCommand.ExecuteAsync(null);
        Assert.Equal(Pages.Accounts, model.Page);
        Assert.Null(model.Account);

        var logs = _root.CreateSubdirectory("logs");
        File.WriteAllText(Path.Combine(logs.FullName, "latest.log"), "game output");
        await model.ReadLogCommand.ExecuteAsync(null);
        Assert.Equal("game output", model.LogText);
    }

    [Fact]
    public void ArchiveProtectsParentsAndRestoresWithoutOverwriting()
    {
        var parent = _root.CreateSubdirectory("versions/base");
        var loader = _root.CreateSubdirectory("versions/loader");
        File.WriteAllText(Path.Combine(parent.FullName, "base.json"), "{}");
        File.WriteAllText(Path.Combine(loader.FullName, "loader.json"), """{"inheritsFrom":"base"}""");
        var archive = new VersionArchive(_root.FullName);
        Assert.Equal(LauncherError.VersionInUse, Assert.Throws<LauncherException>(() => archive.Archive("base")).Code);
        Assert.Throws<LauncherException>(() => archive.Archive(".."));
        archive.Archive("loader");
        Assert.Equal("loader", Assert.Single(archive.List()));
        archive.Restore("loader");
        Assert.True(File.Exists(Path.Combine(loader.FullName, "loader.json")));
        archive.Archive("loader");
        Directory.CreateDirectory(loader.FullName);
        Assert.Throws<IOException>(() => archive.Restore("loader"));
        Assert.Single(archive.List());
    }

    [Fact]
    public void ToggleModPreservesContentsAndDoesNotOverwriteExistingFiles()
    {
        var mods = _root.CreateSubdirectory("mods");
        var path = Path.Combine(mods.FullName, "Example.jar");
        File.WriteAllText(path, "jar");
        File.WriteAllText(Path.Combine(mods.FullName, "config.txt"), "config");
        var model = new MainViewModel(new LauncherSettings { GameDirectory = _root.FullName });
        model.ListModsCommand.Execute(null);
        var mod = Assert.Single(model.Mods);
        model.ToggleModCommand.Execute(mod);
        var disabled = Assert.Single(model.Mods);
        Assert.False(disabled.Enabled);
        Assert.Equal("jar", File.ReadAllText(path + ".disabled"));
        model.ToggleModCommand.Execute(disabled);
        Assert.True(Assert.Single(model.Mods).Enabled);
        File.WriteAllText(path + ".disabled", "other");
        Assert.Throws<IOException>(() => mod.Toggle());
        Assert.Equal("jar", File.ReadAllText(path));
        Assert.Equal("other", File.ReadAllText(path + ".disabled"));
    }

    [Fact]
    public async Task BackupFromWorldListContainsTheLevelAndItsRegions()
    {
        var world = _root.CreateSubdirectory("saves/测试世界");
        File.WriteAllText(Path.Combine(world.FullName, "level.dat"), "level");
        File.WriteAllText(Path.Combine(world.FullName, "session.lock"), "lock");
        var region = world.CreateSubdirectory("region");
        File.WriteAllText(Path.Combine(region.FullName, "r.0.0.mca"), "data");
        var model = new MainViewModel(new LauncherSettings { GameDirectory = _root.FullName });
        model.ListWorldsCommand.Execute(null);
        Assert.Equal("测试世界", model.SelectedWorld?.Id);
        await model.BackupWorldCommand.ExecuteAsync(null);
        var archive = Assert.Single(_root.GetFiles("*.zip", SearchOption.AllDirectories));
        using var backup = ZipFile.OpenRead(archive.FullName);
        Assert.NotNull(backup.GetEntry("level.dat"));
        Assert.NotNull(backup.GetEntry("region/r.0.0.mca"));
        Assert.Null(backup.GetEntry("session.lock"));
        Assert.True(File.Exists(Path.Combine(world.FullName, "level.dat")));
    }

    [Fact]
    public async Task BackupLibraryCanRestoreAWorld()
    {
        var world = _root.CreateSubdirectory("saves/world");
        File.WriteAllText(Path.Combine(world.FullName, "level.dat"), "before");
        var model = new MainViewModel(new LauncherSettings { GameDirectory = _root.FullName });
        model.ListWorldsCommand.Execute(null);
        await model.BackupWorldCommand.ExecuteAsync(null);
        File.WriteAllText(Path.Combine(world.FullName, "level.dat"), "after");
        await model.RestoreBackupCommand.ExecuteAsync(null);
        Assert.Equal("before", File.ReadAllText(Path.Combine(world.FullName, "level.dat")));
    }

    [Fact]
    public async Task BackupCannotSelectAParentDirectory()
    {
        var invalid = new QuickPlay("singleplayer", "../outside", "world");
        await Assert.ThrowsAsync<LauncherException>(() =>
            WorldBackup.CreateAsync(_root.FullName, invalid, TestContext.Current.CancellationToken));
        Assert.Empty(_root.EnumerateFileSystemInfos());
    }

    [Fact]
    public void InstanceLibraryFiltersAndSortsByAxolotlCategories()
    {
        var settings = new LauncherSettings
        {
            Installations =
            [
                new Installation { Name = "Create", Kind = InstanceKind.Modpack, Group = "生存" },
                new Installation { Name = "测试服务器", Kind = InstanceKind.Server, Group = "联机" },
                new Installation { Name = "原版", Kind = InstanceKind.Custom }
            ]
        };
        var model = new MainViewModel(settings);
        model.InstanceFilter = "整合包";
        Assert.Single(model.VisibleInstallations);
        Assert.Equal("Create", model.VisibleInstallations[0].Name);
        model.InstanceFilter = "全部实例";
        model.InstanceGroup = "联机";
        Assert.Equal("测试服务器", Assert.Single(model.VisibleInstallations).Name);
    }
}
