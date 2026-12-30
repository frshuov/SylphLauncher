using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using SylphLauncher.Desktop;
using SylphLauncher.Desktop.ViewModels;
using SylphLauncher.Desktop.Views;

[assembly: AvaloniaTestApplication(typeof(SylphLauncher.Tests.WindowTests))]

namespace SylphLauncher.Tests;

public sealed class WindowTests
{
    [Fact]
    public void ArticleTextPreservesPlainNewsAndFormatsPatchNotes()
    {
        var article = new Core.LauncherArticle("News", "2026-01-01", "A < B", null, null, null, null, null, null);
        Assert.Equal("A < B", DisplayText.ArticleBody(article, null));
        Assert.Equal("A & B\nC", DisplayText.ArticleBody(article, "<p>A &amp; B</p><p>C</p>"));
    }

    [Fact]
    public async Task SignInShowsTheDesktopMessageForInvalidClientId()
    {
        var model = new MainViewModel(new LauncherSettings());
        await model.SignInCommand.ExecuteAsync(null);
        Assert.Equal("请先在账号管理中填写微软应用的客户端 ID。", model.Status);
        Assert.Null(model.Account);
    }

    public static AppBuilder BuildAvaloniaApp() =>
        AppBuilder.Configure<App>().UseSkia().UseHeadless(new AvaloniaHeadlessPlatformOptions { UseHeadlessDrawing = false });

    [AvaloniaFact]
    public void SourceAndVersionPickersUpdateIndependentSelections()
    {
        var model = new MainViewModel(new LauncherSettings());
        model.Versions.Replace([new("1.21.1", Core.VersionKind.Release, true, true),
            new("1.20.1", Core.VersionKind.Release, false)], "1.21.1");
        var window = new MainWindow { DataContext = model, Width = 940, Height = 640 };
        window.Show();
        try
        {
            var navigation = window.FindControl<ListBox>("Navigation")!;
            navigation.SelectedIndex = Pages.Settings;
            Dispatcher.UIThread.RunJobs();
            var settings = Assert.IsType<SettingsPage>(((NavigationItem)navigation.SelectedItem!).View);
            settings.FindControl<ComboBox>("SourcePicker")!.SelectedIndex = 1;
            Assert.Equal(Core.DownloadSource.BmclApi, model.Settings.DownloadSource);
            model.NavigateCommand.Execute(Pages.Downloads);
            Dispatcher.UIThread.RunJobs();
            var download = Assert.IsType<DownloadsPage>(((NavigationItem)navigation.SelectedItem!).View);
            download.FindControl<ListBox>("AvailableVersions")!.SelectedIndex = 1;
            Assert.Equal("1.20.1", model.Versions.Candidate?.Id);
            Assert.Equal("1.21.1", model.Current.Version);
            model.NavigateCommand.Execute(Pages.Home);
            Dispatcher.UIThread.RunJobs();
            var home = Assert.IsType<HomePage>(((NavigationItem)navigation.SelectedItem!).View);
            Assert.True(home.FindControl<Button>("Play")!.Bounds.Height >= 40);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void RenderPagesWithTheCurrentInstallation()
    {
        var model = new MainViewModel(new LauncherSettings());
        model.Versions.Replace([new("26.4.1", Core.VersionKind.Release, true, true, true),
            new("26.4", Core.VersionKind.Release, false), new("1.21.5", Core.VersionKind.Release, false)], "26.4.1");
        var window = new MainWindow { DataContext = model, Width = 940, Height = 640 };
        window.Show();
        try
        {
            foreach (var page in new[] { Pages.Home, Pages.Profiles, Pages.Versions, Pages.Downloads, Pages.Mods, Pages.Files,
                         Pages.Worlds, Pages.Screenshots, Pages.Skins, Pages.Logs, Pages.Settings, Pages.Accounts })
            {
                model.Page = page;
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                using var image = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(940, 640));
                image.Render(window);
                var navigation = window.FindControl<ListBox>("Navigation")!;
                var item = Assert.IsType<NavigationItem>(navigation.SelectedItem);
                Assert.Equal(page, navigation.SelectedIndex);
                Assert.True(item.View.Bounds.Width > 500);
                Assert.Same(model, item.View.DataContext);
                Assert.Same(model.Current, window.FindControl<ComboBox>("Installations")!.SelectedItem);
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ProfileIconsSurviveSerialization()
    {
        var profile = new Installation();
        var png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");
        profile.IconData = png;
        var json = System.Text.Json.JsonSerializer.Serialize(profile);
        var loaded = System.Text.Json.JsonSerializer.Deserialize<Installation>(json)!;
        Assert.NotNull(loaded.Icon);
        Assert.Equal(png, loaded.IconData);
        Assert.Throws<InvalidDataException>(() => loaded.IconData = [1, 2]);
        loaded.IconData = profile.IconData = null;
    }

    [AvaloniaFact]
    public void RotateBothSkinModels()
    {
        using var texture = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(64, 64));
        var preview = new SkinPreview { Skin = texture };
        preview.Measure(new Size(240, 360));
        preview.Arrange(new Rect(0, 0, 240, 360));
        using var frame = new Avalonia.Media.Imaging.RenderTargetBitmap(new PixelSize(240, 360));
        foreach (var slim in new[] { true, false })
        foreach (var angle in new[] { -90, -25, 0, 90, 180 })
        {
            preview.Slim = slim;
            preview.Angle = angle;
            frame.Render(preview);
        }
    }

    [AvaloniaFact]
    public void InstallationPickerFollowsCreationAndSelection()
    {
        var settings = new LauncherSettings();
        var model = new MainViewModel(settings);
        var first = model.Current;
        var window = new MainWindow { DataContext = model };
        window.Show();
        try
        {
            var picker = window.FindControl<ComboBox>("Installations")!;
            Assert.Same(first, picker.SelectedItem);
            model.NewInstallationCommand.Execute("copy");
            Dispatcher.UIThread.RunJobs();
            Assert.Same(model.Current, picker.SelectedItem);
            Assert.NotSame(first, picker.SelectedItem);
            Assert.Equal(1, model.Page);
            picker.SelectedIndex = 0;
            Assert.Same(first, model.Current);
            Assert.Equal(2, settings.Installations.Count);
        }
        finally
        {
            window.Close();
        }
    }
}
