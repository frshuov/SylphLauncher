using System;
using System.Collections.Generic;
using System.Buffers.Binary;
using System.IO;
using System.Text.Json.Serialization;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop;

public sealed partial class Installation : ObservableObject
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string? OfficialProfileId { get; init; }
    [ObservableProperty] public partial string Name { get; set; } = "默认配置";
    [ObservableProperty] public partial InstanceKind Kind { get; set; } = InstanceKind.Custom;
    [ObservableProperty] public partial string Group { get; set; } = "";
    [ObservableProperty] public partial string? SourceId { get; set; }
    [ObservableProperty] public partial bool PackManaged { get; set; }
    [ObservableProperty] public partial string? ExternalDirectory { get; set; }
    [ObservableProperty] public partial string? Version { get; set; }
    [ObservableProperty] public partial byte[]? IconData { get; set; }
    [ObservableProperty, JsonIgnore] public partial Bitmap? Icon { get; private set; }

    partial void OnIconDataChanging(byte[]? value)
    {
        Bitmap? image = null;
        if (value != null)
        {
            if (value.Length is < 24 or > 524288 ||
                !value.AsSpan(0, 8).SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }) ||
                BinaryPrimitives.ReadUInt32BigEndian(value.AsSpan(16)) is 0 or > 512 ||
                BinaryPrimitives.ReadUInt32BigEndian(value.AsSpan(20)) is 0 or > 512)
                throw new InvalidDataException("请选择不超过 512×512、512 KiB 的 PNG 图标。");
            using var stream = new MemoryStream(value);
            image = new Bitmap(stream);
        }
        var previous = Icon;
        Icon = image;
        previous?.Dispose();
    }
    public int Channel { get; set; }
    public LaunchOptions Launch { get; init; } = new();
    [ObservableProperty] public partial DateTimeOffset? LastPlayed { get; set; }
    public List<RecentWorld> Recent { get; init; } = [];

    public Installation Copy(string? officialProfileId = null) => new()
    {
        OfficialProfileId = officialProfileId,
        Name = Name + " 副本",
        Kind = Kind,
        Group = Group,
        SourceId = SourceId,
        PackManaged = PackManaged,
        IconData = IconData,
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
