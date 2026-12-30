using System;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class SkinsPage : UserControl
{
    public SkinsPage() => InitializeComponent();

    private async void ImportSkin(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model) return;
        try
        {
            var files = await TopLevel.GetTopLevel(this)!.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
            {
                Title = "导入皮肤", FileTypeFilter = [new FilePickerFileType("PNG") { Patterns = ["*.png"] }]
            });
            if (files.FirstOrDefault()?.TryGetLocalPath() is { } path)
                await model.ImportSkinAsync(path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }

    private async void ExportSkin(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { SelectedSkin: { } skin } model) return;
        try
        {
            var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "导出皮肤", SuggestedFileName = "skin.png", DefaultExtension = "png"
            });
            if (file?.TryGetLocalPath() is { } path)
                File.Copy(skin.Path, path, overwrite: true);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }
}
