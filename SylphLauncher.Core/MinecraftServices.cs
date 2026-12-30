using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace SylphLauncher.Core;

public sealed record Texture(string Id, string State, string Url, string? Alias, string? Variant);
public sealed record PlayerProfile(string Id, string Name, Texture[] Skins, Texture[] Capes);

internal sealed class MinecraftServices(HttpClient http, string accessToken)
{
    private sealed record Entitlement(string Name);
    private sealed record License(Entitlement[] Items);

    public async Task<bool> OwnsJavaAsync(CancellationToken token)
    {
        using var response = await SendAsync(HttpMethod.Get, "entitlements/mcstore", null, token);
        var license = await response.Content.ReadFromJsonAsync<License>(token);
        if (license?.Items == null)
            throw new InvalidDataException("无法读取游戏许可。");
        return license.Items.Any(item => item.Name is "game_minecraft" or "product_minecraft");
    }

    public async Task<PlayerProfile> GetProfileAsync(CancellationToken token)
    {
        using var response = await SendAsync(HttpMethod.Get, "minecraft/profile", null, token);
        var profile = await response.Content.ReadFromJsonAsync<PlayerProfile>(token);
        if (profile == null || !Guid.TryParse(profile.Id, out var uuid) || uuid == Guid.Empty ||
            string.IsNullOrWhiteSpace(profile.Name))
            throw new InvalidDataException("无法读取 Java 版玩家档案。");
        return profile with { Id = uuid.ToString("N"), Skins = profile.Skins ?? [], Capes = profile.Capes ?? [] };
    }

    public async Task UploadSkinAsync(byte[] png, bool slim, CancellationToken token)
    {
        var file = new ByteArrayContent(png);
        file.Headers.ContentType = new MediaTypeHeaderValue("image/png");
        using var body = new MultipartFormDataContent
        {
            { new StringContent(slim ? "slim" : "classic"), "variant" },
            { file, "file", "skin.png" }
        };
        using var response = await SendAsync(HttpMethod.Post, "minecraft/profile/skins", body, token);
    }

    public async Task ResetSkinAsync(CancellationToken token)
    {
        using var response = await SendAsync(HttpMethod.Delete, "minecraft/profile/skins/active", null, token);
    }

    public async Task SetCapeAsync(string? capeId, CancellationToken token)
    {
        using var response = await SendAsync(capeId == null ? HttpMethod.Delete : HttpMethod.Put,
            "minecraft/profile/capes/active", capeId == null ? null : JsonContent.Create(new { capeId }), token);
    }

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, HttpContent? body,
        CancellationToken token)
    {
        using var request = new HttpRequestMessage(method, "https://api.minecraftservices.com/" + path);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        request.Content = body;
        var response = await http.SendAsync(request, token);
        if (response.IsSuccessStatusCode)
            return response;
        using (response)
        {
            var message = response.StatusCode switch
            {
                HttpStatusCode.Unauthorized => "登录已过期，请重新登录。",
                HttpStatusCode.Forbidden => "Minecraft 拒绝了此请求，请检查应用授权和账号设置。",
                HttpStatusCode.NotFound when path == "minecraft/profile" => "请先在 minecraft.net 创建 Java 版玩家档案。",
                HttpStatusCode.TooManyRequests => "请求过于频繁，请稍后再试。",
                _ => $"Minecraft 服务请求失败（{(int)response.StatusCode}）。"
            };
            throw new HttpRequestException(message, null, response.StatusCode);
        }
    }
}
