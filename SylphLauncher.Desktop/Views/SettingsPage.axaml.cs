using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class SettingsPage : UserControl
{
    public SettingsPage() => InitializeComponent();

    private async void ChooseDirectory(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model)
            return;
        try
        {
            var folders = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFolderPickerAsync(new FolderPickerOpenOptions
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
}
