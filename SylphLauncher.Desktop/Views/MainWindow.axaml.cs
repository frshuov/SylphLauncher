using System;
using System.IO;
using System.Linq;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _logTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private WindowState? _previousState;

    public MainWindow()
    {
        InitializeComponent();
        _logTimer.Tick += (_, _) =>
        {
            if (DataContext is MainViewModel { Page: 4 } model && !model.ReadLogCommand.IsRunning)
                model.ReadLogCommand.Execute(null);
        };
        Opened += (_, _) =>
        {
            if (DataContext is MainViewModel model)
                model.PropertyChanged += OnModelChanged;
        };
        Closed += (_, _) =>
        {
            _logTimer.Stop();
            if (DataContext is MainViewModel model)
                model.PropertyChanged -= OnModelChanged;
        };
    }

    private void OnWorldsLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model)
            model.ListWorldsCommand.Execute(null);
    }

    private async void DownloadServer(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model || model.Versions.Selected == null) return;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "保存官方服务端", DefaultExtension = "jar", SuggestedFileName = $"server-{model.Versions.Selected.Id}.jar"
            });
            if (file?.TryGetLocalPath() is { } path)
                await model.DownloadServerAsync(path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(MainViewModel.IsRunning) || sender is not MainViewModel model)
            return;
        if (model.IsRunning)
        {
            _logTimer.Start();
            if (!model.Settings.MinimizeOnLaunch) return;
            _previousState = WindowState;
            WindowState = WindowState.Minimized;
        }
        else
        {
            _logTimer.Stop();
            if (_previousState.HasValue) WindowState = _previousState.Value;
            _previousState = null;
            if (model.Page == 4) model.ReadLogCommand.Execute(null);
        }
    }

    private void OnNewsLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model && model.News.Articles.Length == 0 && !model.News.LoadCommand.IsRunning)
            model.News.LoadCommand.Execute(null);
    }

    private void ChangeInstallation(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel model && sender is ComboBox { SelectedItem: Installation installation })
            model.SelectInstallation(installation);
    }

    private async void RemoveInstallation(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        if (model.Settings.Installations.Count <= 1)
        {
            model.Status = "至少保留一个安装配置。";
            return;
        }
        if (await ConfirmAsync("删除配置", $"删除「{model.Current.Name}」？游戏文件和存档将保留。"))
            model.RemoveInstallation();
    }

    private async void LeaveRealm(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { SelectedRealm: { } realm } model || !model.CanLeaveRealm) return;
        if (await ConfirmAsync("退出 Realm", $"退出「{realm.Name}」？重新加入需要所有者再次邀请。"))
            await model.LeaveRealmAsync(realm);
    }

    private async System.Threading.Tasks.Task<bool> ConfirmAsync(string action, string question)
    {
        var cancel = new Button { Content = "取消" };
        var remove = new Button { Content = action };
        var dialog = new Window
        {
            Title = action, SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
            Content = new StackPanel
            {
                Margin = new Thickness(24), Spacing = 16,
                Children =
                {
                    new TextBlock { Text = question, MaxWidth = 420, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12, Children = { cancel, remove } }
                }
            }
        };
        cancel.Click += (_, _) => dialog.Close(false);
        remove.Click += (_, _) => dialog.Close(true);
        return await dialog.ShowDialog<bool>(this);
    }

    private void LaunchWorld(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RecentWorld item } && DataContext is MainViewModel model)
            model.LaunchCommand.Execute(item);
    }

    private void PinWorld(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RecentWorld item } && DataContext is MainViewModel model)
            model.PinCommand.Execute(item);
    }

    private void ForgetWorld(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: RecentWorld item } && DataContext is MainViewModel model)
            model.ForgetWorldCommand.Execute(item);
    }

    private async void ImportSkin(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "导入皮肤", FileTypeFilter = [new FilePickerFileType("PNG") { Patterns = ["*.png"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await model.ImportSkinAsync(path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private async void ChooseIcon(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择配置图标", FileTypeFilter = [new FilePickerFileType("PNG") { Patterns = ["*.png"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is not { } path) return;
            if (new FileInfo(path).Length > 524288)
                throw new InvalidDataException("图标不能超过 512 KiB。");
            model.Current.IconData = await File.ReadAllBytesAsync(path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private void ClearIcon(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) model.Current.IconData = null;
    }

    private async void ExportSkin(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { SelectedSkin: { } skin } model) return;
        try
        {
            var file = await StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出皮肤", SuggestedFileName = "skin.png", DefaultExtension = "png"
            });
            if (file?.TryGetLocalPath() is { } path)
                File.Copy(skin.Path, path, overwrite: true);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private async void ChooseWorkPath(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "选择实例目录" });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                WorkPath.SetCurrentValue(TextBox.TextProperty, path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private void OnLogLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model)
            model.ReadLogCommand.Execute(null);
    }

    private async void ChooseDirectory(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model)
            return;
        try
        {
            var folders = await StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
            {
                Title = "选择游戏目录", AllowMultiple = false
            });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await model.ChangeDirectoryAsync(path);
        }
        catch (Exception ex)
        {
            model.Status = ex.Message;
        }
    }

    private async void ChooseJava(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model)
            return;
        try
        {
            var files = await StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "选择 Java 可执行文件", AllowMultiple = false
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
                JavaPath.SetCurrentValue(TextBox.TextProperty, path);
        }
        catch (Exception ex)
        {
            model.Status = ex.Message;
        }
    }
}
