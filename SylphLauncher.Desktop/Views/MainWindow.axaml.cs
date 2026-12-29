using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class MainWindow : Window
{
    public MainWindow() => InitializeComponent();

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
