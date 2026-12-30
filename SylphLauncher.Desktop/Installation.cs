using System;
using System.Collections.Generic;
using CommunityToolkit.Mvvm.ComponentModel;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop;

public sealed partial class Installation : ObservableObject
{
    public Guid Id { get; init; } = Guid.NewGuid();
    [ObservableProperty] public partial string Name { get; set; } = "默认配置";
    [ObservableProperty] public partial string? Version { get; set; }
    public int Channel { get; set; }
    public LaunchOptions Launch { get; init; } = new();
    [ObservableProperty] public partial DateTimeOffset? LastPlayed { get; set; }
    public List<RecentWorld> Recent { get; init; } = [];

    public Installation Copy() => new()
    {
        Name = Name + " 副本",
        Version = Version,
        Channel = Channel,
        Launch = Launch.Copy()
    };

    public void Remember(QuickPlay world, string version)
    {
        var previous = Recent.Find(item => item.World.Id == world.Id && item.World.Type == world.Type);
        if (previous != null)
            Recent.Remove(previous);
        Recent.Insert(0, new RecentWorld(world, version, previous?.Pinned ?? false));
        int count = 0;
        Recent.RemoveAll(item => !item.Pinned && ++count > 5);
    }
}

public sealed record RecentWorld(QuickPlay World, string Version, bool Pinned)
{
    public string Title => (Pinned ? "★  " : "") + World.Name;
    public string Detail => World.Type switch
    {
        "singleplayer" => "单人世界 · " + Version,
        "multiplayer" => "服务器 · " + Version,
        _ => "Realms · " + Version
    };
}
