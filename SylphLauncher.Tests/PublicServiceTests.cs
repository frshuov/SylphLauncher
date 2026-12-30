using CmlLib.Core;
using CmlLib.Core.Auth;
using SylphLauncher.Core;
using SylphLauncher.Desktop;

namespace SylphLauncher.Tests;

public sealed class PublicServiceTests
{
    [Fact(Explicit = true)]
    public async Task BuildLatestReleaseCommandsWithoutStartingJava()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Directory.CreateTempSubdirectory("sylph-args-");
        try
        {
            var launcher = new GameLauncher(root.FullName);
            var library = new MinecraftLauncher(root.FullName);
            var manifest = await library.GetAllVersionsAsync(timeout.Token);
            var version = await library.GetVersionAsync(manifest.LatestReleaseName!, timeout.Token);
            string Arguments(QuickPlay? target, bool demo = false)
            {
                var session = MSession.CreateOfflineSession("Player");
                var profile = demo ? null : new PlayerProfile(session.UUID!, "Player", [], []);
                var account = new GameAccount("test", Guid.NewGuid().ToString(), session,
                    DateTime.UtcNow.AddHours(1), profile, null);
                var launch = launcher.BuildOptions(account, new LaunchOptions(), root.FullName,
                    "java", target, Path.Combine(root.FullName, "last.json"));
                launch.NativesDirectory = root.FullName;
                using var process = library.BuildProcess(version, launch);
                return process.StartInfo.Arguments;
            }
            Assert.Contains("--demo", Arguments(null, true));
            Assert.DoesNotContain("--demo", Arguments(null));
            Assert.Contains("--quickPlayPath", Arguments(null));
            Assert.Contains("--quickPlaySingleplayer", Arguments(new QuickPlay("singleplayer", "My Save", "World")));
            Assert.Contains("--quickPlayMultiplayer", Arguments(new QuickPlay("multiplayer", "example.org", "Server")));
            Assert.Contains("--quickPlayRealms", Arguments(new QuickPlay("realms", "420", "Realm")));
        }
        finally { root.Delete(true); }
    }

    [Fact(Explicit = true)]
    public async Task FetchVersionManifestAndLauncherContent()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(60));
        var root = Directory.CreateTempSubdirectory("sylph-test-");
        try
        {
            var versions = await new GameLauncher(root.FullName).GetVersionsAsync(timeout.Token);
            Assert.Single(versions, v => v.LatestRelease);
            Assert.Single(versions, v => v.LatestSnapshot);
            var news = await LauncherContent.LoadAsync(false, timeout.Token);
            Assert.Contains(news, article => article.Link != null);
            var updates = await LauncherContent.LoadAsync(true, timeout.Token);
            var html = await LauncherContent.GetBodyHtmlAsync(updates[0], timeout.Token);
            Assert.False(string.IsNullOrWhiteSpace(html));
            var body = DisplayText.ArticleBody(updates[0], html);
            Assert.False(string.IsNullOrWhiteSpace(body));
            Assert.DoesNotContain("<p>", body);
        }
        finally
        {
            root.Delete(true);
        }
    }
}
