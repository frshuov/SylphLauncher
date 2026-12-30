using Avalonia.Controls;
using Avalonia.Interactivity;
using SylphLauncher.Core;
using SylphLauncher.Desktop.ViewModels;

namespace SylphLauncher.Desktop.Views;

public partial class WorldsPage : UserControl
{
    public WorldsPage() => InitializeComponent();

    private void OnWorldsLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model)
            model.ListWorldsCommand.Execute(null);
    }

    private async void LeaveRealm(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel { SelectedRealm: { } realm } model || !model.CanLeaveRealm) return;
        if (await MainWindow.ConfirmAsync(this, "退出 Realm", $"退出「{realm.Name}」？重新加入需要所有者再次邀请。"))
            await model.LeaveRealmAsync(realm);
    }

    private void OpenWorld(object? sender, RoutedEventArgs e)
    {
        if (DataContext is MainViewModel model && sender is Button { DataContext: LocalWorldEntry world })
            model.OpenWorldDirectory(world);
    }

    private async void DeleteWorld(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel model || sender is not Button { DataContext: LocalWorldEntry world })
            return;
        if (await MainWindow.ConfirmAsync(this, "删除存档", $"删除「{world.Name}」？此操作无法撤销。"))
        {
            model.SelectedWorld = world;
            model.DeleteWorldCommand.Execute(null);
        }
    }
}
