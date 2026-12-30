using Avalonia.Controls;
using Avalonia.Interactivity;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class VersionsPage : UserControl
{
    public VersionsPage() => InitializeComponent();

    private async void ArchiveVersion(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model || model.Versions.LocalSelection is not { } version) return;
        if (await MainWindow.ConfirmAsync(this, "归档版本", $"将 {version.Id} 移到 archived-versions？游戏文件会保留，可在此页恢复。"))
            model.ArchiveVersion(version.Id);
    }
}
