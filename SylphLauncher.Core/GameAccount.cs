using CmlLib.Core.Auth;
using CmlLib.Core.Auth.Microsoft;
using CmlLib.Core.Auth.Microsoft.Sessions;
using XboxAuthNet.Game.Accounts;
using XboxAuthNet.Game.Msal;
using XboxAuthNet.Game.Msal.OAuth;

namespace SylphLauncher.Core;

public sealed class GameAccount
{
    private readonly JELoginHandler? _login;
    private readonly JEGameAccount? _account;
    private MSession _session;

    public string Name => _session.Username!;

    public GameAccount(OfflinePlayer player)
    {
        _session = MSession.CreateOfflineSession(player.Name);
        _session.UUID = player.Id.ToString("N");
    }

    private GameAccount(JELoginHandler login, JEGameAccount account, MSession session)
    {
        _login = login;
        _account = account;
        _session = session;
    }

    public static async Task<GameAccount> SignInAsync(string clientId, CancellationToken cancellationToken)
    {
        if (!Guid.TryParse(clientId, out var id) || id == Guid.Empty)
            throw new ArgumentException("请先在设置中填写微软应用的客户端 ID。");

        var app = MsalClientHelper.BuildApplication(id.ToString());
        var accounts = new InMemoryXboxGameAccountManager(JEGameAccount.FromSessionStorage);
        var login = new JELoginHandlerBuilder
        {
            AccountManager = accounts,
            OAuthProvider = new MsalCodeFlowProvider(app)
        }.Build();

        var account = (JEGameAccount)accounts.NewAccount();
        var session = await login.AuthenticateInteractively(account, cancellationToken);
        return new GameAccount(login, account, session);
    }

    internal async Task<MSession> GetSessionAsync(CancellationToken cancellationToken)
    {
        if (_login != null && _account != null && _account.Token?.Validate() != true)
            _session = await _login.AuthenticateSilently(_account, cancellationToken);

        return _session;
    }
}
