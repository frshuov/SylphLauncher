using System.Net;
using System.Security.Cryptography;
using CmlLib.Core.Files;
using SylphLauncher.Core;
using SylphLauncher.Desktop;

namespace SylphLauncher.Tests;

public sealed class DownloadTests
{
    private static readonly Uri Asset = new("https://resources.download.minecraft.net/ab/abcdef");
    private static readonly byte[] Content = [1, 2, 3, 4];
    private static readonly string Sha1 = Convert.ToHexStringLower(SHA1.HashData(Content));

    [Theory]
    [InlineData("https://resources.download.minecraft.net/ab/abcdef", "/assets/ab/abcdef")]
    [InlineData("https://libraries.minecraft.net/org/file.jar", "/maven/org/file.jar")]
    [InlineData("https://piston-data.mojang.com/v1/objects/hash/client.jar", "/v1/objects/hash/client.jar")]
    [InlineData("https://launcher.mojang.com/v1/objects/hash/java.exe", "/v1/objects/hash/java.exe")]
    [InlineData("https://api.minecraftservices.com/minecraft/profile", null)]
    [InlineData("https://libraries.minecraft.net.example.com/a", null)]
    [InlineData("https://libraries.minecraft.net/private?token=value", null)]
    [InlineData("https://piston-meta.mojang.com/mc/game/version_manifest_v2.json", null)]
    public void RestrictMirrorsToPublicFiles(string url, string? path)
    {
        var result = FileDownloader.MirrorFor(new Uri(url));
        Assert.Equal(path == null ? null : "https://bmclapi2.bangbang93.com" + path, result?.AbsoluteUri);
    }

    [Theory]
    [InlineData(DownloadSource.Official, true, false)]
    [InlineData(DownloadSource.BmclApi, false, false)]
    [InlineData(DownloadSource.BmclApi, true, true)]
    public async Task InstallerUsesSelectedSourceOnlyWithChecksum(DownloadSource source, bool hasHash, bool usesMirror)
    {
        using var folder = new TestFolder();
        var handler = new Handler(_ => Ok(Content));
        using var http = new HttpClient(handler);
        var gameFile = new GameFile("test") { Url = Asset.AbsoluteUri, Path = folder.Path, Size = 4, Hash = hasHash ? Sha1 : null };
        await new GameInstaller(http, source, 2).Install([gameFile], null, null, TestContext.Current.CancellationToken);
        Assert.Equal(usesMirror ? "bmclapi2.bangbang93.com" : Asset.Host, Assert.Single(handler.Requests).Host);
        Assert.Equal(Content, File.ReadAllBytes(folder.Path));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task FallBackToOriginalForBadMirror(bool corrupt)
    {
        using var folder = new TestFolder();
        var handler = new Handler(url => url == Asset ? Ok(Content) :
            corrupt ? Ok([1, 2, 3, 5]) : new HttpResponseMessage(HttpStatusCode.BadGateway));
        using var http = new HttpClient(handler);
        await new FileDownloader(http, DownloadSource.BmclApi).DownloadAsync(Asset, folder.Path, Sha1, 4, null,
            TestContext.Current.CancellationToken);
        Assert.Equal([FileDownloader.MirrorFor(Asset)!, Asset], handler.Requests);
        Assert.Equal(Content, File.ReadAllBytes(folder.Path));
        Assert.Single(folder.Files);
    }

    [Fact]
    public async Task BadSourcePreservesPreviousFile()
    {
        using var folder = new TestFolder();
        File.WriteAllText(folder.Path, "old");
        using var http = new HttpClient(new Handler(_ => Ok([1, 2, 3, 5])));
        var download = new FileDownloader(http, DownloadSource.BmclApi);
        var error = await Assert.ThrowsAsync<LauncherException>(() =>
            download.DownloadAsync(Asset, folder.Path, Sha1, 4, null, TestContext.Current.CancellationToken));
        Assert.Equal(LauncherError.DownloadChecksumMismatch, error.Code);
        Assert.Equal("old", File.ReadAllText(folder.Path));
        Assert.Single(folder.Files);
    }

    [Fact]
    public async Task CancellationDoesNotRetryOrPublish()
    {
        using var folder = new TestFolder();
        using var cancel = new CancellationTokenSource();
        var handler = new Handler(_ =>
        {
            cancel.Cancel();
            throw new OperationCanceledException(cancel.Token);
        });
        using var http = new HttpClient(handler);
        var download = new FileDownloader(http, DownloadSource.BmclApi);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            download.DownloadAsync(Asset, folder.Path, Sha1, 4, null, cancel.Token));
        Assert.Single(handler.Requests);
        Assert.Empty(folder.Files);
    }

    [Fact]
    public void DownloadSettingsAreBackwardCompatible()
    {
        Assert.Equal(DownloadSource.Official, LauncherSettings.Parse("{}").DownloadSource);
        var settings = LauncherSettings.Parse("""{"DownloadSource":1,"ParallelDownloads":12}""");
        Assert.Equal(DownloadSource.BmclApi, settings.DownloadSource);
        Assert.Equal(12, settings.ParallelDownloads);
        var invalid = LauncherSettings.Parse("""{"DownloadSource":55,"ParallelDownloads":0}""");
        Assert.Equal(DownloadSource.Official, invalid.DownloadSource);
        Assert.Equal(1, invalid.ParallelDownloads);
    }

    private static HttpResponseMessage Ok(byte[] bytes) => new(HttpStatusCode.OK) { Content = new ByteArrayContent(bytes) };

    private sealed class TestFolder : IDisposable
    {
        private readonly DirectoryInfo _folder = Directory.CreateTempSubdirectory("sylph-download-");
        public string Path => System.IO.Path.Combine(_folder.FullName, "test");
        public FileInfo[] Files => _folder.GetFiles();
        public void Dispose() => _folder.Delete(true);
    }

    private sealed class Handler(Func<Uri, HttpResponseMessage> handle) : HttpMessageHandler
    {
        public List<Uri> Requests { get; } = [];
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Requests.Add(request.RequestUri!);
            return Task.FromResult(handle(request.RequestUri!));
        }
    }
}
