using SylphLauncher.Desktop;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Tests;

public sealed class ContentTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sylph-content-");

    public void Dispose() => _root.Delete(true);

    [Fact]
    public void FilesAndScreenshotsAreScopedToTheActiveInstance()
    {
        var root = _root.FullName;
        Directory.CreateDirectory(Path.Combine(root, "screenshots"));
        Directory.CreateDirectory(Path.Combine(root, "libraries", "internal"));
        File.WriteAllText(Path.Combine(root, "options.txt"), "options");
        File.WriteAllText(Path.Combine(root, "screenshots", "test.png"), "png");
        File.WriteAllText(Path.Combine(root, "libraries", "internal", "hidden.jar"), "jar");

        var model = new MainViewModel(new LauncherSettings { GameDirectory = root });
        model.NavigateCommand.Execute(Pages.Files);
        model.ListFilesCommand.Execute(null);
        Assert.Contains(model.Files, item => item.Name == "options.txt");
        Assert.DoesNotContain(model.Files, item => item.Name.Contains("hidden.jar"));
        model.NavigateCommand.Execute(Pages.Screenshots);
        model.ListScreenshotsCommand.Execute(null);
        Assert.Single(model.Screenshots);
        Assert.Equal("test.png", model.Screenshots[0].Name);
    }
}
