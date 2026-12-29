using System;
using System.IO;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SylphLauncher.Core;
using SylphLauncher.Desktop.ViewModels;
using SylphLauncher.Desktop.Views;

namespace SylphLauncher.Desktop;

public partial class App : Application
{
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var gameDirectory = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "SylphLauncher", ".minecraft");
            var viewModel = new MainViewModel(new GameLauncher(gameDirectory));
            desktop.MainWindow = new MainWindow { DataContext = viewModel };
            desktop.MainWindow.Opened += (_, _) => viewModel.LoadReleasesCommand.Execute(null);
            desktop.MainWindow.Closed += (_, _) => viewModel.LaunchCommand.Cancel();
        }

        base.OnFrameworkInitializationCompleted();
    }
}
