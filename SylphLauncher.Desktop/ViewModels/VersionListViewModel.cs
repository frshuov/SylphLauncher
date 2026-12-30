using System;
using System.Collections.Generic;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class VersionListViewModel : ViewModelBase
{
    private IReadOnlyList<GameVersion> _versions = [];

    public const string Releases = "正式版";
    public const string Snapshots = "快照";
    public const string Historical = "历史版本";
    public const string Local = "本地";
    public const string All = "全部";

    public string[] Filters { get; } = [Releases, Snapshots, Historical, Local, All];
    public LoaderType[] LoaderTypes { get; } = Enum.GetValues<LoaderType>();

    [ObservableProperty] public partial string Filter { get; set; } = Releases;
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<GameVersion> Items { get; private set; } = [];
    [ObservableProperty] public partial GameVersion? Selected { get; set; }
    [ObservableProperty] public partial LoaderType LoaderType { get; set; }
    [ObservableProperty] public partial IReadOnlyList<ModLoader> Loaders { get; private set; } = [];
    [ObservableProperty] public partial ModLoader? SelectedLoader { get; set; }

    public bool SupportsLoaders => Selected?.Kind is VersionKind.Release or VersionKind.Snapshot;

    public string? Latest(int channel) => _versions.FirstOrDefault(version =>
        channel == 1 ? version.LatestRelease : version.LatestSnapshot)?.Id;

    public void Select(string? id) => Replace(_versions, id);

    public GameVersion? Find(string id) => _versions.FirstOrDefault(item => item.Id == id);

    public void Replace(IReadOnlyList<GameVersion> versions, string? selectedId)
    {
        _versions = versions;
        var selected = versions.FirstOrDefault(v => v.Id == selectedId);
        Filter = selected?.Kind switch
        {
            VersionKind.Snapshot => Snapshots,
            VersionKind.Historical => Historical,
            VersionKind.Custom => Local,
            _ => versions.Any(v => v.Kind == VersionKind.Release) ? Releases : Local
        };
        Search = "";
        ApplyFilter(selectedId);
    }

    public void MarkInstalled(string id)
    {
        var versions = _versions.Select(v => v.Id == id ? v with { IsLocal = true } : v).ToList();
        if (!versions.Any(v => v.Id == id))
            versions.Insert(0, new GameVersion(id, VersionKind.Custom, true));
        Replace(versions, id);
    }

    private void ApplyFilter(string? selectedId)
    {
        var search = Search.Trim();
        Items = _versions.Where(v => Filter switch
        {
            Releases => v.Kind == VersionKind.Release,
            Snapshots => v.Kind == VersionKind.Snapshot,
            Historical => v.Kind == VersionKind.Historical,
            Local => v.IsLocal,
            _ => true
        }).Where(v => v.Id.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.Id.Equals(search, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Selected = Items.FirstOrDefault(v => v.Id == selectedId) ?? Items.FirstOrDefault();
    }

    partial void OnFilterChanged(string value) => ApplyFilter(Selected?.Id);
    partial void OnSearchChanged(string value) => ApplyFilter(null);
    partial void OnLoaderTypeChanged(LoaderType value) => SetLoaders([]);

    partial void OnSelectedChanged(GameVersion? value)
    {
        OnPropertyChanged(nameof(SupportsLoaders));
        SetLoaders([]);
    }

    public void SetLoaders(IReadOnlyList<ModLoader> loaders)
    {
        Loaders = loaders;
        SelectedLoader = loaders.FirstOrDefault();
    }
}
