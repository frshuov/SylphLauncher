using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class DownloadsPage : UserControl
{
    public DownloadsPage() => InitializeComponent();

    private async void DownloadServer(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model || model.Versions.Candidate == null) return;
        try
        {
            var file = await TopLevel.GetTopLevel(this)!.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "保存官方服务端", DefaultExtension = "jar", SuggestedFileName = $"server-{model.Versions.Candidate.Id}.jar"
            });
            if (file?.TryGetLocalPath() is { } path)
                await model.DownloadServerAsync(path);
        }
        catch (Exception ex) { model.Status = ex.Message; }
    }
}
