using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace SylphLauncher.Core;

public sealed record Realm(long Id, string Name, string Owner, string? Motd, string State, bool Expired,
    string? OwnerUuid = null)
{
    public bool CanJoin => !Expired && State == "OPEN";
    public string Summary => Owner + " · " + (Expired ? "已过期" : CanJoin ? "开放中" : "未开放");

    public bool CanLeave(PlayerProfile player) =>
        Id > 0 && Guid.TryParse(OwnerUuid, out var owner) && owner != Guid.Empty &&
        Guid.TryParse(player.Id, out var id) && id != owner &&
        !string.Equals(Owner, player.Name, StringComparison.OrdinalIgnoreCase);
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
        using var request = CreateRequest(player, release);
        using var response = await Client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
        var list = await response.Content.ReadFromJsonAsync<RealmList>(token);
        return list?.Servers ?? [];
    }

    public static async Task LeaveAsync(GameAccount player, string release, Realm realm, CancellationToken token)
    {
        using var request = CreateRequest(player, release, realm);
        using var response = await Client.SendAsync(request, token);
        response.EnsureSuccessStatusCode();
    }

    internal static HttpRequestMessage CreateRequest(GameAccount player, string release, Realm? leave = null)
    {
        if (!player.IsOnlinePlayer || player.ExpiresOn <= DateTime.UtcNow)
            throw new InvalidOperationException("请使用拥有 Java 版的账号在线登录。");
        if (!Regex.IsMatch(release, @"^[0-9]+(\.[0-9]+){1,2}$") ||
            !Regex.IsMatch(player.Name, @"^[A-Za-z0-9_]{1,16}$"))
            throw new InvalidOperationException("请先刷新正式版列表并检查账号。");
        if (leave != null && !leave.CanLeave(player.Profile!))
            throw new InvalidOperationException("只能退出由其他玩家拥有的 Realm。");

        const string host = "https://pc.realms.minecraft.net/";
        var request = leave == null ? new HttpRequestMessage(HttpMethod.Get, host + "worlds")
            : new HttpRequestMessage(HttpMethod.Delete, host + $"invites/{leave.Id}");
        var sid = $"token:{player.Session.AccessToken}:{player.Profile!.Id}";
        request.Headers.Add("Cookie", $"sid={sid};user={player.Name};version={release}");
        request.Headers.Add("Is-Prerelease", "false");
        return request;
    }
}
