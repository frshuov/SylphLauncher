using System.Net.Http.Json;
using System.Text.RegularExpressions;

namespace SylphLauncher.Core;

public enum RealmStatus
{
    Open,
    Closed,
    Expired
}

public sealed record Realm(long Id, string Name, string Owner, string? Motd, string State, bool Expired,
    string? OwnerUuid = null)
{
    public RealmStatus Status => (Expired, State) switch
    {
        (true, _) => RealmStatus.Expired,
        (_, "OPEN") => RealmStatus.Open,
        _ => RealmStatus.Closed
    };

    public bool CanJoin => Status == RealmStatus.Open;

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
        if (player.Profile is not { } profile || player.IsOffline || player.ExpiresOn <= DateTime.UtcNow)
            throw new LauncherException(LauncherError.OnlineAccountRequired);
        if (!Regex.IsMatch(release, @"^[0-9]+(\.[0-9]+){1,2}$") ||
            !Regex.IsMatch(profile.Name, @"^[A-Za-z0-9_]{1,16}$"))
            throw new LauncherException(LauncherError.InvalidRealmRequest);
        if (leave != null && !leave.CanLeave(profile))
            throw new LauncherException(LauncherError.CannotLeaveRealm);

        const string host = "https://pc.realms.minecraft.net/";
        var request = leave == null ? new HttpRequestMessage(HttpMethod.Get, host + "worlds")
            : new HttpRequestMessage(HttpMethod.Delete, host + $"invites/{leave.Id}");
        var sid = $"token:{player.Session.AccessToken}:{profile.Id}";
        request.Headers.Add("Cookie", $"sid={sid};user={profile.Name};version={release}");
        request.Headers.Add("Is-Prerelease", "false");
        return request;
    }
}
