using System.Text.Json;
using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using Microsoft.Identity.Client;
using Microsoft.Identity.Client.Extensions.Msal;
using XboxAuthNet.Game;
using XboxAuthNet.Game.Accounts;
using XboxAuthNet.Game.Msal;

namespace SylphLauncher.Core;

public sealed record SavedAccount(string Id, string Name)
{
    public override string ToString() => Name;
}

public sealed class AccountManager(string dataDirectory)
{
    private static readonly HttpClient Http = new();
    private IPublicClientApplication? _app;
    private Storage? _profiles;
    private sealed record VerifiedPlayer(string AccountId, string Name, string Uuid, DateTime ExpiresOn);

    public string ClientId { get; private set; } = "";

    public async Task ConfigureAsync(string clientId)
    {
        if (!Guid.TryParse(clientId, out var id) || id == Guid.Empty)
            throw new ArgumentException("请先在设置中填写微软应用的客户端 ID。");
        if (_app != null && id.ToString() == ClientId)
            return;

        Directory.CreateDirectory(dataDirectory);
        var app = MsalClientHelper.BuildApplication(id.ToString());
        MsalCacheSettings Cache(string key) => new()
        {
            CacheDir = dataDirectory,
            CacheFileName = $"{key}-{id}.bin",
            KeyChainServiceName = "SylphLauncher",
            KeyChainAccountName = $"{id}-{key}",
            LinuxKeyRingSchema = "io.github.frshuov.sylphlauncher",
            LinuxKeyRingLabel = "Sylph Launcher",
            LinuxKeyRingAttr2 = new("Account", $"{id}-{key}")
        };
        await MsalClientHelper.RegisterCache(app, Cache("msal"));
        _profiles = Storage.Create(Cache("profiles").ToStorageCreationPropertiesBuilder().Build(), null);
        _app = app;
        ClientId = id.ToString();
    }

    private List<VerifiedPlayer> ReadPlayers()
    {
        var data = _profiles!.ReadData();
        return data is { Length: > 0 } ? JsonSerializer.Deserialize<List<VerifiedPlayer>>(data) ?? [] : [];
    }

    public async Task<SavedAccount[]> ListAsync()
    {
        var players = ReadPlayers();
        var accounts = await _app!.GetAccountsAsync();
        return accounts.Select(account =>
        {
            var id = account.HomeAccountId.Identifier;
            return new SavedAccount(id, players.Find(p => p.AccountId == id)?.Name ?? account.Username);
        }).ToArray();
    }

    public async Task<GameAccount> SignInAsync(string? accountId, CancellationToken token)
    {
        var app = _app ?? throw new InvalidOperationException("请先配置微软客户端 ID。");
        AuthenticationResult result;
        if (accountId == null)
        {
            result = await app.AcquireTokenInteractive(MsalClientHelper.XboxScopes)
                .WithPrompt(Prompt.SelectAccount).WithUseEmbeddedWebView(false).ExecuteAsync(token);
        }
        else
        {
            var account = await app.GetAccountAsync(accountId)
                ?? throw new InvalidOperationException("找不到已保存的账号，请重新登录。");
            result = await app.AcquireTokenSilent(MsalClientHelper.XboxScopes, account).ExecuteAsync(token);
        }

        var id = result.Account.HomeAccountId.Identifier;
        var xbox = await ExchangeAsync(app, result, Http, token);
        var minecraft = xbox.Token ?? throw new InvalidOperationException("未获取到 Minecraft 登录令牌。");
        if (string.IsNullOrWhiteSpace(minecraft.AccessToken))
            throw new InvalidOperationException("Minecraft 登录失败。");
        var services = new MinecraftServices(Http, minecraft.AccessToken);
        var ownsGame = await services.OwnsJavaAsync(token);
        var players = ReadPlayers();
        players.RemoveAll(p => p.AccountId == id);
        if (!ownsGame)
            _profiles!.WriteData(JsonSerializer.SerializeToUtf8Bytes(players));

        var profile = ownsGame ? await services.GetProfileAsync(token) : null;
        if (profile != null)
        {
            players.Add(new VerifiedPlayer(id, profile.Name, profile.Id, minecraft.ExpiresOn));
            _profiles!.WriteData(JsonSerializer.SerializeToUtf8Bytes(players));
        }

        var session = xbox.ToLauncherSession();
        session.UUID = profile?.Id ?? Guid.Empty.ToString("N");
        session.Username = profile?.Name ?? "Player";
        return new GameAccount(id, ClientId, session, minecraft.ExpiresOn, profile, services);
    }

    internal static async Task<JEGameAccount> ExchangeAsync(IPublicClientApplication app, AuthenticationResult result,
        HttpClient http, CancellationToken token)
    {
        var builder = new JELoginHandlerBuilder
        {
            HttpClient = http,
            AccountManager = new InMemoryXboxGameAccountManager(JEGameAccount.FromSessionStorage)
        };
        var flow = builder.Build().CreateAuthenticatorWithNewAccount(token);
        flow.AddAuthenticatorWithoutValidator(new MsalOAuthBuilder(app).FromResult(result));
        flow.AddAuthenticatorWithoutValidator(builder.XboxAuthProvider.AuthenticateInteractively());
        flow.AddForceJEAuthenticator(je => je.TokenAuthenticator());
        return JEGameAccount.FromSessionStorage(await flow.ExecuteAsync());
    }

    public async Task<GameAccount> PlayOfflineAsync(string accountId)
    {
        if (await _app!.GetAccountAsync(accountId) == null)
            throw new InvalidOperationException("请先登录微软账号。");
        var player = ReadPlayers().Find(p => p.AccountId == accountId && p.ExpiresOn > DateTime.UtcNow)
            ?? throw new InvalidOperationException("没有有效的本机授权，请联网登录。");
        var session = MSession.CreateOfflineSession(player.Name);
        session.UUID = player.Uuid;
        var profile = new PlayerProfile(player.Uuid, player.Name, [], []);
        return new GameAccount(accountId, ClientId, session, player.ExpiresOn, profile, null);
    }

    public async Task RemoveAsync(string id)
    {
        var players = ReadPlayers();
        players.RemoveAll(p => p.AccountId == id);
        _profiles!.WriteData(JsonSerializer.SerializeToUtf8Bytes(players));
        if (await _app!.GetAccountAsync(id) is { } account)
            await _app.RemoveAsync(account);
    }
}
