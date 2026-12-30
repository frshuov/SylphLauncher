using Avalonia.Controls;
using Avalonia.Interactivity;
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
}
