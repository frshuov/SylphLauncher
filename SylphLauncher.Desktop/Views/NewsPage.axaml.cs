using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class NewsPage : UserControl
{
    public NewsPage() => InitializeComponent();

    private void OnNewsLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model && model.News.Articles.Length == 0 && !model.News.LoadCommand.IsRunning)
            model.News.LoadCommand.Execute(null);
    }
}
