using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public sealed record NavigationItem(string Title, Geometry Icon, Control View);

public partial class MainWindow : Window
{
    private readonly DispatcherTimer _logTimer = new() { Interval = TimeSpan.FromSeconds(2) };
    private WindowState? _previousState;

    public MainWindow()
    {
        InitializeComponent();
        Navigation.ItemsSource = new NavigationItem[]
        {
            new("启动游戏", Geometry.Parse("M3 11L12 3L21 11V20H15V14H9V20H3Z"), new HomePage()),
            new("实例库", Geometry.Parse("M3 6H7M11 6H21M3 12H14M18 12H21M3 18H5M9 18H21M7 4H11V8H7ZM14 10H18V14H14ZM5 16H9V20H5Z"), new ProfilesPage()),
            new("本地版本", Geometry.Parse("M12 2L22 7L12 12L2 7ZM2 12L12 17L22 12M2 17L12 22L22 17"), new VersionsPage()),
            new("下载游戏", Geometry.Parse("M12 3V15M6 9L12 15L18 9M3 15V20H21V15"), new DownloadsPage()),
            new("本地模组", Geometry.Parse("M3 7L12 2L21 7V17L12 22L3 17ZM3 7L12 12L21 7M12 12V22"), new ModsPage()),
            new("实例文件", Geometry.Parse("M4 4H20V20H4ZM7 8H17M7 12H17M7 16H14"), new FilesPage()),
            new("本地存档", Geometry.Parse("M3 5L9 3L15 6L21 4V19L15 21L9 18L3 20ZM9 3V18M15 6V21"), new WorldsPage()),
            new("游戏截图", Geometry.Parse("M2 4H22V20H2ZM2 17L8 11L13 16L16 13L22 19M16 7A1.5 1.5 0 1 0 16 10A1.5 1.5 0 1 0 16 7"), new ScreenshotsPage()),
            new("皮肤与披风", Geometry.Parse("M8 3Q12 10 16 3L22 6L20 12L17 11V21H7V11L4 12L2 6Z"), new SkinsPage()),
            new("新闻与更新", Geometry.Parse("M4 3H18V19Q18 21 20 21H5Q3 21 3 19V3ZM18 8H22V19Q22 21 20 21M7 7H14M7 11H14M7 15H11"), new NewsPage()),
            new("游戏日志", Geometry.Parse("M3 4H21V20H3ZM7 9L10 12L7 15M13 15H17"), new LogsPage()),
            new("启动器设置", Geometry.Parse("M10 2H14L15 5L18 6L21 6L22 10L20 12L21 15L22 17L19 20L16 19L14 22H10L8 19L5 20L2 17L4 12L2 9L4 5L8 5ZM12 8A4 4 0 1 0 12 16A4 4 0 1 0 12 8"), new SettingsPage()),
            new("账号管理", Geometry.Parse("M12 3A4 4 0 1 0 12 11A4 4 0 1 0 12 3M4 21V19Q4 14 12 14Q20 14 20 19V21Z"), new AccountsPage()),
        };
        _logTimer.Tick += (_, _) =>
        {
            if (DataContext is MainViewModel { Page: Pages.Logs } model && !model.ReadLogCommand.IsRunning)
                model.ReadLogCommand.Execute(null);
        };
        Opened += (_, _) =>
        {
            if (DataContext is MainViewModel model)
                model.PropertyChanged += OnModelChanged;
        };
        Closed += (_, _) =>
        {
            _logTimer.Stop();
            if (DataContext is MainViewModel model)
                model.PropertyChanged -= OnModelChanged;
        };
    }

    private void OnModelChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs args)
    {
        if (args.PropertyName != nameof(MainViewModel.IsRunning) || sender is not MainViewModel model)
            return;
        if (model.IsRunning)
        {
            _logTimer.Start();
            if (!model.Settings.MinimizeOnLaunch) return;
            _previousState = WindowState;
            WindowState = WindowState.Minimized;
        }
        else
        {
            _logTimer.Stop();
            if (_previousState.HasValue) WindowState = _previousState.Value;
            _previousState = null;
            if (model.Page == Pages.Logs) model.ReadLogCommand.Execute(null);
        }
    }

    private void ChangeInstallation(object? sender, SelectionChangedEventArgs e)
    {
        if (DataContext is MainViewModel model && sender is ComboBox { SelectedItem: Installation installation })
            model.SelectInstallation(installation);
    }

    internal static async System.Threading.Tasks.Task<bool> ConfirmAsync(Control owner, string action, string question)
    {
        var cancel = new Button { Content = "取消" };
        var remove = new Button { Content = action };
        var dialog = new Window
        {
            Title = action, SizeToContent = SizeToContent.WidthAndHeight,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, CanResize = false,
            Content = new StackPanel
            {
                Margin = new Thickness(24), Spacing = 16,
                Children =
                {
                    new TextBlock { Text = question, MaxWidth = 420, TextWrapping = Avalonia.Media.TextWrapping.Wrap },
                    new StackPanel { Orientation = Avalonia.Layout.Orientation.Horizontal, Spacing = 12, Children = { cancel, remove } }
                }
            }
        };
        cancel.Click += (_, _) => dialog.Close(false);
        remove.Click += (_, _) => dialog.Close(true);
        return await dialog.ShowDialog<bool>((Window)TopLevel.GetTopLevel(owner)!);
    }
}
