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
    public const string All = "全部";

    public string[] Filters { get; } = [Releases, Snapshots, Historical, All];
    public LoaderType[] LoaderTypes { get; } = Enum.GetValues<LoaderType>();

    [ObservableProperty] public partial string Filter { get; set; } = Releases;
    [ObservableProperty] public partial string Search { get; set; } = "";
    [ObservableProperty] public partial IReadOnlyList<GameVersion> Items { get; private set; } = [];
    [ObservableProperty] public partial GameVersion? Selected { get; set; }
    [ObservableProperty] public partial GameVersion? Candidate { get; set; }
    [ObservableProperty] public partial GameVersion? LocalSelection { get; set; }
    [ObservableProperty] public partial string LocalSearch { get; set; } = "";
    [ObservableProperty] public partial GameVersion[] Installed { get; private set; } = [];
    [ObservableProperty] public partial LoaderType LoaderType { get; set; }
    [ObservableProperty] public partial IReadOnlyList<ModLoader> Loaders { get; private set; } = [];
    [ObservableProperty] public partial ModLoader? SelectedLoader { get; set; }

    public bool SupportsLoaders => Candidate?.Kind is VersionKind.Release or VersionKind.Snapshot;

    public string? Latest(int channel) => _versions.FirstOrDefault(version =>
        channel == 1 ? version.LatestRelease : version.LatestSnapshot)?.Id;

    public void Select(string? id)
    {
        Selected = id == null ? _versions.FirstOrDefault(v => v.LatestRelease) ?? _versions.FirstOrDefault() : Find(id);
        LocalSelection = Installed.FirstOrDefault(v => v.Id == Selected?.Id) ?? Installed.FirstOrDefault();
    }

    public GameVersion? Find(string id) => _versions.FirstOrDefault(item => item.Id == id);

    public void Replace(IReadOnlyList<GameVersion> versions, string? selectedId)
    {
        _versions = versions;
        ApplyLocalFilter();
        Select(selectedId);
        ApplyFilter(Candidate?.Id ?? selectedId);
    }

    public void UpdateLocal(IReadOnlyList<GameVersion> local)
    {
        var ids = local.Select(v => v.Id).ToHashSet();
        var remote = _versions.Where(v => v.Kind != VersionKind.Custom)
            .Select(v => v with { IsLocal = ids.Contains(v.Id) });
        Replace(remote.UnionBy(local, v => v.Id).ToArray(), Selected?.Id);
    }

    public void MarkInstalled(string id)
    {
        var versions = _versions.Select(v => v.Id == id ? v with { IsLocal = true } : v).ToList();
        if (!versions.Any(v => v.Id == id))
            versions.Insert(0, new GameVersion(id, VersionKind.Custom, true));
        Replace(versions, id);
    }

    private void ApplyLocalFilter()
    {
        var id = LocalSelection?.Id ?? Selected?.Id;
        Installed = _versions.Where(v => v.IsLocal && v.Id.Contains(LocalSearch.Trim(), StringComparison.OrdinalIgnoreCase))
            .OrderBy(v => v.Id).ToArray();
        LocalSelection = Installed.FirstOrDefault(v => v.Id == id) ?? Installed.FirstOrDefault();
    }

    private void ApplyFilter(string? selectedId)
    {
        var search = Search.Trim();
        Items = _versions.Where(v => v.Kind != VersionKind.Custom).Where(v => Filter switch
        {
            Releases => v.Kind == VersionKind.Release,
            Snapshots => v.Kind == VersionKind.Snapshot,
            Historical => v.Kind == VersionKind.Historical,
            _ => true
        }).Where(v => v.Id.Contains(search, StringComparison.OrdinalIgnoreCase))
            .OrderByDescending(v => v.Id.Equals(search, StringComparison.OrdinalIgnoreCase))
            .ToArray();
        Candidate = Items.FirstOrDefault(v => v.Id == selectedId) ?? Items.FirstOrDefault();
    }

    partial void OnFilterChanged(string value) => ApplyFilter(Candidate?.Id);
    partial void OnLocalSearchChanged(string value) => ApplyLocalFilter();
    partial void OnSearchChanged(string value) => ApplyFilter(null);
    partial void OnLoaderTypeChanged(LoaderType value) => SetLoaders([]);

    partial void OnCandidateChanged(GameVersion? value)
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
