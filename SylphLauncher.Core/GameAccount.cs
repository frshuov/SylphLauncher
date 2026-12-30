using CmlLib.Core.Auth;

namespace SylphLauncher.Core;

public sealed class GameAccount
{
    public string AccountId { get; }
    public string Name => Profile?.Name ?? "试玩";
    public PlayerProfile? Profile { get; private set; }
    public bool IsDemo => Profile == null;
    public bool IsOffline => _services == null;
    public bool IsOnlinePlayer => !IsDemo && !IsOffline;
    internal MSession Session { get; }
    public DateTime ExpiresOn { get; }
    public string ClientId { get; }
    private readonly MinecraftServices? _services;

    internal GameAccount(string accountId, string clientId, MSession session, DateTime expiresOn,
        PlayerProfile? profile, MinecraftServices? services)
    {
        AccountId = accountId;
        ClientId = clientId;
        Session = session;
        ExpiresOn = expiresOn;
        Profile = profile;
        _services = services;
    }

    public async Task RefreshProfileAsync(CancellationToken token)
    {
        Profile = await Services.GetProfileAsync(token);
    }

    public Task UploadSkinAsync(byte[] png, bool slim, CancellationToken token) =>
        Services.UploadSkinAsync(png, slim, token);

    public Task ResetSkinAsync(CancellationToken token) => Services.ResetSkinAsync(token);

    public Task SetCapeAsync(string? capeId, CancellationToken token) => Services.SetCapeAsync(capeId, token);

    public Task<Realm[]> GetRealmsAsync(string release, CancellationToken token) =>
        Realms.ListAsync(this, release, token);

    public Task LeaveRealmAsync(string release, Realm realm, CancellationToken token) =>
        Realms.LeaveAsync(this, release, realm, token);

    private MinecraftServices Services => IsOnlinePlayer && ExpiresOn > DateTime.UtcNow
        ? _services!
        : throw new InvalidOperationException("需要在线登录并拥有 Java 版才能管理外观。");
}
