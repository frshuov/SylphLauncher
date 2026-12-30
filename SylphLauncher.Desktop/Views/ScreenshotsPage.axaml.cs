using Avalonia.Controls;
using Avalonia.Interactivity;
using System.IO;
using SylphLauncher.Core;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class ScreenshotsPage : UserControl
{
    public ScreenshotsPage() => InitializeComponent();

    private void Open(object? sender, RoutedEventArgs e)
    {
        if (sender is Button { DataContext: LocalContent content } && DataContext is MainViewModel model)
            model.OpenContent(content);
    }

    private void OpenFolder(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model && sender is Button { DataContext: LocalContent content })
            model.OpenContent(new LocalContent("", Path.GetDirectoryName(content.FullPath)!, 0, content.LastModified));
    }
}
