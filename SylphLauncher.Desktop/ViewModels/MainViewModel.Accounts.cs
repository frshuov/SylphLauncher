using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SylphLauncher.Core;

namespace SylphLauncher.Desktop.ViewModels;

public partial class MainViewModel
{
    private readonly AccountManager _accounts = new(LauncherSettings.Root);
    [ObservableProperty] public partial SavedAccount[] SavedAccounts { get; private set; } = [];
    [ObservableProperty] public partial SavedAccount? SelectedAccount { get; set; }
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PlayerName), nameof(LaunchLabel), nameof(PlayLabel))]
    public partial GameAccount? Account { get; private set; }

    partial void OnAccountChanged(GameAccount? value)
    {
        Realms = [];
        SelectedRealm = null;
    }

    public string PlayerName => Account switch
    {
        null => "尚未登录",
        { Profile: null } => "试玩",
        { IsOffline: true } => $"{Account.Name} · 离线",
        _ => Account.Profile.Name
    };
    public string LaunchLabel => Account switch
    {
        null => "登录并启动",
        { IsDemo: true } => "试玩游戏",
        _ => "启动游戏"
    };

    private async Task ListAccountsAsync()
    {
        SavedAccounts = await _accounts.ListAsync();
        SelectedAccount = SavedAccounts.FirstOrDefault(a => a.Id == Settings.AccountId) ?? SavedAccounts.FirstOrDefault();
    }

    [RelayCommand]
    private Task RestoreAccountsAsync() => RunAsync("正在载入本机账号…", async token =>
    {
        await _accounts.ConfigureAsync(Settings.ClientId);
        await ListAccountsAsync();
        if (Settings.AccountId != null && SelectedAccount?.Id == Settings.AccountId)
            await LoginAsync(Settings.AccountId, Settings.LocalOnly, token);
        else Status = "选择已保存的账号，或添加微软账号。";
    });

    [RelayCommand]
    private Task SignInAsync() => RunAsync("请在浏览器中完成微软登录…", token => LoginAsync(null, false, token));

    [RelayCommand]
    private Task SwitchAccountAsync() => RunAsync("正在切换账号…", token =>
        LoginAsync(SelectedAccount?.Id ?? throw new InvalidOperationException("请选择账号。"), false, token));

    [RelayCommand]
    private Task OfflineAsync() => RunAsync("正在检查本机授权…", token =>
        LoginAsync(SelectedAccount?.Id ?? throw new InvalidOperationException("请选择账号。"), true, token));

    private async Task<GameAccount> LoginAsync(string? id, bool offline, CancellationToken token)
    {
        await _accounts.ConfigureAsync(Settings.ClientId);
        var wasOffline = Account?.IsOffline == true;
        var player = offline && id != null ? await _accounts.PlayOfflineAsync(id) : await _accounts.SignInAsync(id, token);
        Account = player;
        Settings.AccountId = player.AccountId;
        if (offline || wasOffline)
            Settings.LocalOnly = offline;
        await ListAccountsAsync();
        UpdateAppearance(player.Profile);
        Status = player.IsDemo ? "未找到 Java 版权益，可以试玩最新正式版。" : $"已登录 {PlayerName}。";
        return player;
    }

    private async Task<GameAccount> GetPlayerAsync(CancellationToken token)
    {
        if (Account == null)
            return await LoginAsync(SelectedAccount?.Id, false, token);
        if (!string.Equals(Account.ClientId, Settings.ClientId.Trim(), StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException("客户端 ID 已更改，请重新登录。");
        if (Account.ExpiresOn > DateTime.UtcNow.AddMinutes(2))
            return Account;
        if (Account.IsOffline)
            throw new InvalidOperationException("本机授权过期，请联网登录。");
        return await LoginAsync(Account.AccountId, false, token);
    }

    [RelayCommand]
    private Task SignOutAsync() => RunAsync("正在移除本机账号…", async _ =>
    {
        if (SelectedAccount is not { } saved) return;
        await _accounts.RemoveAsync(saved.Id);
        if (Settings.AccountId == saved.Id)
        {
            Settings.AccountId = null;
            Account = null;
            UpdateAppearance(null);
        }
        await ListAccountsAsync();
        Status = "已从本机移除账号。";
    });
}
