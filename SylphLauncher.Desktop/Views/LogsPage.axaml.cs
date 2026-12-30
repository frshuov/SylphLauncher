using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class LogsPage : UserControl
{
    public LogsPage() => InitializeComponent();

    private void OnLogLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model)
            model.ReadLogCommand.Execute(null);
    }
}
