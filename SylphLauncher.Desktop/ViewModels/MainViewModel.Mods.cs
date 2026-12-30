using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    private LocalMod[] _mods = [];
    [ObservableProperty] public partial string ModSearch { get; set; } = "";
    [ObservableProperty] public partial LocalMod[] Mods { get; private set; } = [];

    partial void OnModSearchChanged(string value) => FilterMods();

    private void FilterMods() =>
        Mods = _mods.Where(mod => mod.Name.Contains(ModSearch.Trim(), StringComparison.OrdinalIgnoreCase)).ToArray();

    [RelayCommand]
    private void ListMods()
    {
        try
        {
            _mods = LocalMod.List(WorkingDirectory);
            FilterMods();
        }
        catch (Exception ex)
        {
            _mods = Mods = [];
            Status = ErrorMessages.For(ex);
        }
    }

    [RelayCommand]
    private void ToggleMod(LocalMod mod)
    {
        if (IsBusy || !_mods.Contains(mod)) return;
        try
        {
            if (Current.PackManaged)
                throw new InvalidOperationException("整合包实例仍由来源管理，请先解除整合包关联。");
            mod.Toggle();
            Status = mod.Enabled ? $"已停用 {mod.Name}" : $"已启用 {mod.Name}";
        }
        catch (Exception ex) { Status = ErrorMessages.For(ex); }
        ListMods();
    }

    [RelayCommand]
    private void UnlinkPack()
    {
        if (!Current.PackManaged) return;
        Current.PackManaged = false;
        Current.SourceId = null;
        Save();
        Status = "已解除整合包关联，现在可以单独管理模组。";
    }
}
