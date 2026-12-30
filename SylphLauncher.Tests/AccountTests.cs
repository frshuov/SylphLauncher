using System.Net;
using System.Text;
using Microsoft.Identity.Client;
using XboxAuthNet.Game.Msal;
using SylphLauncher.Core;

namespace SylphLauncher.Tests;

public sealed class AccountTests
{
    [Fact]
    public async Task ExchangeMicrosoftSessionForGameToken()
    {
        var app = MsalClientHelper.BuildApplication(Guid.NewGuid().ToString());
        var expiry = DateTimeOffset.UtcNow.AddHours(1);
        var result = new AuthenticationResult("ms-test", false, "test", expiry, expiry,
            "consumers", null, null, MsalClientHelper.XboxScopes, Guid.NewGuid());
        var calls = new List<string>();
        using var http = new HttpClient(new Stub(request =>
        {
            var host = request.RequestUri!.Host;
            calls.Add(host);
            if (host == "api.minecraftservices.com")
            {
                Assert.Equal("/authentication/login_with_xbox", request.RequestUri.AbsolutePath);
                return Json("""{"access_token":"game-test","token_type":"Bearer","expires_in":3600}""");
            }
            return Json($$$"""
                {"IssueInstant":"2025-01-01T00:00:00Z","NotAfter":"{{{expiry:O}}}","Token":"xbox-test",
                 "DisplayClaims":{"xui":[{"uhs":"42","xid":"17","gtg":"Test"}]}}
                """);
        }));
        var session = await AccountManager.ExchangeAsync(app, result, http, CancellationToken.None);
        Assert.Equal("game-test", session.Token?.AccessToken);
        Assert.Equal(["user.auth.xboxlive.com", "xsts.auth.xboxlive.com", "xsts.auth.xboxlive.com",
            "api.minecraftservices.com"], calls);
    }

    [Fact]
    public async Task NoOfflineAccessWithAnEmptyCache()
    {
        if (!OperatingSystem.IsWindows()) return;
        var root = Directory.CreateTempSubdirectory("sylph-accounts-");
        try
        {
            var manager = new AccountManager(root.FullName);
            await manager.ConfigureAsync(Guid.NewGuid().ToString());
            Assert.Empty(await manager.ListAsync());
            var error = await Assert.ThrowsAsync<LauncherException>(() => manager.PlayOfflineAsync("test"));
            Assert.Equal(LauncherError.SignInRequired, error.Code);
        }
        finally { root.Delete(true); }
    }

    [Theory]
    [InlineData("product_minecraft", true)]
    [InlineData("game_minecraft", true)]
    [InlineData("game_minecraft_bedrock", false)]
    [InlineData("unrelated", false)]
    public async Task RequireJavaLicense(string name, bool expected)
    {
        using var http = new HttpClient(new Stub(request =>
        {
            Assert.Equal("https://api.minecraftservices.com/entitlements/mcstore", request.RequestUri?.AbsoluteUri);
            Assert.Equal("Bearer test", request.Headers.Authorization?.ToString());
            return Json($$"""{"items":[{"name":"{{name}}"}]}""");
        }));
        var services = new MinecraftServices(http, "test");
        Assert.Equal(expected, await services.OwnsJavaAsync(CancellationToken.None));
    }

    [Fact]
    public async Task LicenseServiceFailureDoesNotGrantAccess()
    {
        using var http = new HttpClient(new Stub(_ => new HttpResponseMessage(HttpStatusCode.Forbidden)));
        var services = new MinecraftServices(http, "test");
        var error = await Assert.ThrowsAsync<HttpRequestException>(() => services.OwnsJavaAsync(CancellationToken.None));
        Assert.Equal(HttpStatusCode.Forbidden, error.StatusCode);
    }

    [Fact]
    public async Task ProfileRequiresValidUuid()
    {
        using var http = new HttpClient(new Stub(_ => Json("""{"name":"Steve","id":"test"}""")));
        var services = new MinecraftServices(http, "test");
        var error = await Assert.ThrowsAsync<LauncherException>(() => services.GetProfileAsync(CancellationToken.None));
        Assert.Equal(LauncherError.InvalidProfile, error.Code);
    }

    [Fact]
    public async Task MissingProfileRetainsTheServiceFailure()
    {
        using var http = new HttpClient(new Stub(_ => new HttpResponseMessage(HttpStatusCode.NotFound)));
        var services = new MinecraftServices(http, "test");
        var error = await Assert.ThrowsAsync<LauncherException>(() => services.GetProfileAsync(CancellationToken.None));
        Assert.Equal(LauncherError.ProfileNotFound, error.Code);
        Assert.Equal(HttpStatusCode.NotFound, Assert.IsType<HttpRequestException>(error.InnerException).StatusCode);
    }

    [Theory]
    [InlineData("OPEN", false, RealmStatus.Open, true)]
    [InlineData("CLOSED", false, RealmStatus.Closed, false)]
    [InlineData("OPEN", true, RealmStatus.Expired, false)]
    [InlineData("CLOSED", true, RealmStatus.Expired, false)]
    public void ExpirationTakesPrecedenceOverRealmState(string state, bool expired, RealmStatus expected, bool canJoin)
    {
        var realm = new Realm(42, "World", "Owner", null, state, expired);
        Assert.Equal(expected, realm.Status);
        Assert.Equal(canJoin, realm.CanJoin);
    }

    [Fact]
    public async Task SkinAndCapeRequestsUseSeparateResources()
    {
        var calls = new List<string>();
        using var http = new HttpClient(new Stub(request =>
        {
            calls.Add($"{request.Method} {request.RequestUri?.AbsolutePath}");
            if (request.Method == HttpMethod.Post)
                Assert.Equal("multipart/form-data", request.Content?.Headers.ContentType?.MediaType);
            return new HttpResponseMessage(HttpStatusCode.NoContent);
        }));
        var api = new MinecraftServices(http, "test");
        await api.UploadSkinAsync([1], true, CancellationToken.None);
        await api.ResetSkinAsync(CancellationToken.None);
        await api.SetCapeAsync("test", CancellationToken.None);
        await api.SetCapeAsync(null, CancellationToken.None);
        Assert.Equal(["POST /minecraft/profile/skins", "DELETE /minecraft/profile/skins/active",
            "PUT /minecraft/profile/capes/active", "DELETE /minecraft/profile/capes/active"], calls);
    }

    [Fact]
    public void RealmLeaveRequestCannotTargetAnOwnedRealm()
    {
        using var http = new HttpClient(new Stub(_ => throw new InvalidOperationException()));
        var profile = new PlayerProfile(Guid.NewGuid().ToString("N"), "Tester", [], []);
        var session = CmlLib.Core.Auth.MSession.CreateOfflineSession("Tester");
        var player = new GameAccount("test", "test", session, DateTime.UtcNow.AddHours(1), profile,
            new MinecraftServices(http, "test"));
        var realm = new Realm(42, "Test", "Owner", null, "OPEN", false, Guid.NewGuid().ToString());
        using var leave = Realms.CreateRequest(player, "26.4.1", realm);
        Assert.Equal(HttpMethod.Delete, leave.Method);
        Assert.Equal("https://pc.realms.minecraft.net/invites/42", leave.RequestUri?.AbsoluteUri);
        var owned = Assert.Throws<LauncherException>(() =>
            Realms.CreateRequest(player, "26.4.1", realm with { OwnerUuid = profile.Id }));
        Assert.Equal(LauncherError.CannotLeaveRealm, owned.Code);
        var unknown = Assert.Throws<LauncherException>(() =>
            Realms.CreateRequest(player, "26.4.1", realm with { OwnerUuid = null }));
        Assert.Equal(LauncherError.CannotLeaveRealm, unknown.Code);
    }

    [Fact]
    public void OnlyOpenMinecraftArticles()
    {
        var item = new LauncherArticle("News", "2026-01-01", "", "", "https://www.minecraft.net/article",
            null, null, null, null);
        Assert.NotNull(item.Link);
        Assert.Null((item with { ReadMoreLink = "file:///bad" }).Link);
        Assert.Null((item with { ReadMoreLink = "https://minecraft.net.example.org/" }).Link);
    }

    private static HttpResponseMessage Json(string content) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(content, Encoding.UTF8, "application/json")
    };

    private sealed class Stub(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(respond(request));
    }
}
