using System;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using SylphLauncher.Desktop.ViewModels;
using SylphLauncher.Desktop.Views;

namespace SylphLauncher.Desktop;

public partial class App : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            MainViewModel viewModel;
            string? settingsError = null;
            try
            {
                viewModel = new MainViewModel(LauncherSettings.Load());
            }
            catch (Exception ex)
            {
                viewModel = new MainViewModel(new LauncherSettings());
                settingsError = $"无法读取设置，已使用默认值。请检查后手动保存。{ex.Message}";
            }

            desktop.MainWindow = new MainWindow { DataContext = viewModel };
            desktop.MainWindow.Opened += async (_, _) =>
            {
                await viewModel.InitializeAsync();
                if (settingsError != null)
                    viewModel.Status = settingsError;
            };
            desktop.MainWindow.Closed += (_, _) =>
            {
                viewModel.Cancel();
                if (settingsError == null)
                    viewModel.Save();
            };
        }
        base.OnFrameworkInitializationCompleted();
    }
}
