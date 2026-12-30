using Avalonia.Controls;
using Avalonia.Interactivity;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class HomePage : UserControl
{
    public HomePage() => InitializeComponent();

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
}
