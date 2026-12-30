using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class ModsPage : UserControl
{
    public ModsPage() => InitializeComponent();

    private void OnModsLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model) model.ListModsCommand.Execute(null);
    }

    private void Toggle(object? sender, RoutedEventArgs e)
    {
        if (sender is Button button && DataContext is MainViewModel model)
            model.ToggleModCommand.Execute(button.DataContext);
    }
}
