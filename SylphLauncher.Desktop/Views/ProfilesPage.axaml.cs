using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class ProfilesPage : UserControl
{
    public ProfilesPage() => InitializeComponent();

    private void SelectInstance(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel model && sender is ListBox { SelectedItem: Installation installation })
            model.SelectInstallation(installation);
    }

    private async void ImportDirectory(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var folders = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFolderPickerAsync(
                new FolderPickerOpenOptions { Title = "选择已有的 .minecraft 或实例目录" });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await model.ImportInstanceAsync(path);
        }
        catch (Exception ex)
        {
            model.Status = ex.Message;
        }
    }

    private async void ImportPackage(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(
                new FilePickerOpenOptions
                {
                    Title = "选择 Modrinth 整合包或 ZIP",
                    AllowMultiple = false,
                    FileTypeFilter = [new FilePickerFileType("整合包") { Patterns = ["*.mrpack", "*.zip"] }]
                });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await model.ImportPackageAsync(path);
        }
        catch (Exception ex)
        {
            model.Status = ex.Message;
        }
    }

    private async void RemoveInstallation(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        if (model.Settings.Installations.Count <= 1)
        {
            model.Status = "至少保留一个安装配置。";
            return;
        }
        if (await MainWindow.ConfirmAsync(this, "删除配置", $"删除「{model.Current.Name}」？游戏文件和存档将保留。"))
            model.RemoveInstallation();
    }

    private async void RemoveInstallationFiles(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        if (model.Settings.Installations.Count <= 1)
        {
            model.Status = "至少保留一个安装配置。";
            return;
        }
        if (await MainWindow.ConfirmAsync(this, "删除文件", $"删除「{model.Current.Name}」及其游戏文件、存档和备份？此操作无法撤销。"))
        {
            try { model.RemoveInstallation(true); }
            catch (Exception ex) { model.Status = ex.Message; }
        }
    }

    private async void ChooseIcon(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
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

    private async void ChooseWorkPath(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var folders = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions { Title = "选择实例目录" });
            if (folders.FirstOrDefault()?.TryGetLocalPath() is { } path)
                WorkPath.SetCurrentValue(TextBox.TextProperty, path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private async void ChooseJava(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model)
            return;
        try
        {
            var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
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

    private void SelectJava(object? sender, SelectionChangedEventArgs e)
    {
        if (sender is ComboBox { SelectedItem: string path } box)
        {
            JavaPath.SetCurrentValue(TextBox.TextProperty, path);
            box.SelectedItem = null;
        }
    }
}
