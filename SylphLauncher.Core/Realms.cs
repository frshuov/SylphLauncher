using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace SylphLauncher.Core;

public sealed record Realm(long Id, string Name, string Owner, string? Motd, string State, bool Expired)
{
    public bool CanJoin => !Expired && State == "OPEN";
    public string Summary => Owner + " · " + (Expired ? "已过期" : CanJoin ? "开放中" : "未开放");
}

internal static class Realms
{
    private static readonly HttpClient Client = new(new HttpClientHandler
    {
        AllowAutoRedirect = false,
        UseCookies = false
    });

    private sealed record RealmList(Realm[] Servers);

    public static async Task<Realm[]> ListAsync(GameAccount player, string release, CancellationToken token)
    {
        if (!player.IsOnlinePlayer || player.ExpiresOn <= DateTime.UtcNow)
            throw new InvalidOperationException("请使用拥有 Java 版的账号在线登录。");
        if (!Regex.IsMatch(release, @"^[0-9]+(\.[0-9]+){1,2}$") ||
            !Regex.IsMatch(player.Name, @"^[A-Za-z0-9_]{1,16}$"))
            throw new InvalidOperationException("请先刷新正式版列表并检查账号。");

        using var request = new HttpRequestMessage(HttpMethod.Get, "https://pc.realms.minecraft.net/worlds");
        var sid = $"token:{player.Session.AccessToken}:{player.Profile!.Id}";
        request.Headers.Add("Cookie", $"sid={sid};user={player.Name};version={release}");
        request.Headers.Add("Is-Prerelease", "false");
        using var response = await Client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        var list = await response.Content.ReadFromJsonAsync<RealmList>(token);
        return list?.Servers ?? [];
    }
}
