using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Avalonia.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    private static readonly HttpClient Textures = new() { MaxResponseContentBufferSize = 1024 * 1024 };
    [ObservableProperty] public partial Texture[] Capes { get; private set; } = [];
    [ObservableProperty] public partial Texture? SelectedCape { get; set; }
    [ObservableProperty] public partial SavedSkin? SelectedSkin { get; set; }
    [ObservableProperty] public partial Bitmap? Preview { get; private set; }
    [ObservableProperty] public partial string SkinName { get; set; } = "";
    [ObservableProperty] public partial bool Slim { get; set; }

    private void UpdateAppearance(PlayerProfile? profile)
    {
        Capes = profile?.Capes ?? [];
        SelectedCape = Capes.FirstOrDefault(cape => cape.State == "ACTIVE");
    }

    partial void OnSelectedSkinChanged(SavedSkin? value)
    {
        Preview?.Dispose();
        Preview = null;
        if (value == null) return;
        try
        {
            Preview = new Bitmap(value.Path);
            SkinName = value.Name;
            Slim = value.Slim;
        }
        catch (Exception ex)
        {
            Status = $"无法打开皮肤。{ex.Message}";
        }
    }

    public Task ImportSkinAsync(string path) => RunAsync("正在导入皮肤…", async token =>
    {
        if (new FileInfo(path).Length > 1024 * 1024)
            throw new InvalidDataException("皮肤文件不能超过 1 MiB。");
        var data = await File.ReadAllBytesAsync(path, token);
        await SaveSkinAsync(data, System.IO.Path.GetFileNameWithoutExtension(path), false, token);
    });

    private async Task SaveSkinAsync(byte[] data, string name, bool slim, CancellationToken token)
    {
        if (data.Length < 24 || !data.AsSpan(0, 8).SequenceEqual(new byte[] {137, 80, 78, 71, 13, 10, 26, 10}) ||
            System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(16)) != 64 ||
            System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(data.AsSpan(20)) is not (32 or 64))
            throw new InvalidDataException("请选择 64×64 或 64×32 的 PNG 皮肤。");
        using var image = new Bitmap(new MemoryStream(data));
        var skin = new SavedSkin(Guid.NewGuid(), name, slim);
        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(skin.Path)!);
        await File.WriteAllBytesAsync(skin.Path, data, token);
        Settings.Skins.Add(skin);
        SelectedSkin = skin;
        Settings.Save();
        Status = "皮肤已加入本地收藏。";
    }

    [RelayCommand]
    private Task DownloadSkinAsync() => RunAsync("正在读取当前皮肤…", async token =>
    {
        var player = await GetPlayerAsync(token);
        await player.RefreshProfileAsync(token);
        UpdateAppearance(player.Profile);
        var active = player.Profile!.Skins.FirstOrDefault(s => s.State == "ACTIVE");
        if (active == null || !Uri.TryCreate(active.Url, UriKind.Absolute, out var uri) ||
            uri.Host != "textures.minecraft.net" || !uri.AbsolutePath.StartsWith("/texture/"))
            throw new InvalidOperationException("没有可下载的当前皮肤。");
        var data = await Textures.GetByteArrayAsync("https://textures.minecraft.net" + uri.AbsolutePath, token);
        await SaveSkinAsync(data, player.Profile.Name, active.Variant == "SLIM", token);
    });

    [RelayCommand]
    private void EditSkin()
    {
        if (SelectedSkin == null || string.IsNullOrWhiteSpace(SkinName)) return;
        var index = Settings.Skins.IndexOf(SelectedSkin);
        var replacement = SelectedSkin with { Name = SkinName.Trim(), Slim = Slim };
        Settings.Skins[index] = replacement;
        SelectedSkin = replacement;
        Save();
    }

    [RelayCommand]
    private void DeleteSkin()
    {
        if (SelectedSkin is not { } skin) return;
        try
        {
            SelectedSkin = null;
            File.Delete(skin.Path);
            Settings.Skins.Remove(skin);
            SelectedSkin = Settings.Skins.FirstOrDefault();
            Save();
        }
        catch (Exception ex)
        {
            Status = ex.Message;
        }
    }

    [RelayCommand]
    private Task ChangeAppearanceAsync(string action) => RunAsync("正在更新玩家外观…", async token =>
    {
        var player = await GetPlayerAsync(token);
        switch (action)
        {
            case "upload":
                if (SelectedSkin == null || Preview == null)
                    throw new InvalidOperationException("请先选择或导入皮肤。");
                var data = await File.ReadAllBytesAsync(SelectedSkin.Path, token);
                await player.UploadSkinAsync(data, Slim, token);
                break;
            case "reset": await player.ResetSkinAsync(token); break;
            case "hide": await player.SetCapeAsync(null, token); break;
            case "cape":
                if (SelectedCape == null) throw new InvalidOperationException("请选择披风。");
                await player.SetCapeAsync(SelectedCape.Id, token);
                break;
        }
        await player.RefreshProfileAsync(token);
        UpdateAppearance(player.Profile);
        Status = "外观已同步。";
    });
}

public sealed record SavedSkin(Guid Id, string Name, bool Slim)
{
    [System.Text.Json.Serialization.JsonIgnore]
    public string Path => System.IO.Path.Combine(LauncherSettings.Root, "skins", Id.ToString("N") + ".png");
}
