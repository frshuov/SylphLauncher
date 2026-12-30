using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.IO.Compression;
using SylphLauncher.Core;

namespace SylphLauncher.Tests;

public sealed class ModrinthTests : IDisposable
{
    private readonly DirectoryInfo _root = Directory.CreateTempSubdirectory("sylph-modrinth-");

    public void Dispose() => _root.Delete(true);

    [Fact]
    public void SearchUrlEscapesQueriesAndRestrictsProjectsToMods()
    {
        var uri = ModrinthCatalog.BuildSearchUri("sodium + iris");
        Assert.Equal("api.modrinth.com", uri.Host);
        Assert.Contains("sodium%20%2B%20iris", uri.Query);
        Assert.Contains("project_type%3Amod", uri.Query);
    }

    [Fact]
    public async Task SearchAndVersionsUsePublicApiResponses()
    {
        using var http = new HttpClient(new Handler(request => request.RequestUri!.AbsolutePath switch
        {
            "/v2/search" => Json("""{"hits":[{"project_id":"abc","title":"Test","description":"Desc","downloads":1}]}"""),
            "/v2/project/abc/version" => Json("""[{"id":"v1","name":"Release","version_number":"1.0","game_versions":["1.20.1"],"loaders":["fabric"],"files":[]}]"""),
            _ => new HttpResponseMessage(HttpStatusCode.NotFound)
        }));
        var catalog = new ModrinthCatalog(http);
        var projects = await catalog.SearchAsync("test", TestContext.Current.CancellationToken);
        Assert.Equal("abc", Assert.Single(projects).Id);
        var versions = await catalog.GetVersionsAsync("abc", "1.20.1", "Fabric", TestContext.Current.CancellationToken);
        Assert.Equal("1.0", Assert.Single(versions).VersionNumber);
    }

    [Fact]
    public async Task InstallVerifiesThePrimaryFileAndRejectsOtherHosts()
    {
        var data = Encoding.UTF8.GetBytes("mod");
        var hash = Convert.ToHexStringLower(SHA1.HashData(data));
        using var http = new HttpClient(new Handler(request => request.RequestUri!.Host == "cdn.modrinth.com"
            ? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(data) }
            : new HttpResponseMessage(HttpStatusCode.NotFound)));
        var catalog = new ModrinthCatalog(http);
        var version = new ModrinthVersion("v", "Test", "1.0", ["1.20.1"], ["fabric"],
            [new(new Dictionary<string, string> { ["sha1"] = hash },
                "https://cdn.modrinth.com/data/test.jar", "test.jar", true, data.Length)]);
        var path = await catalog.InstallAsync(version, _root.FullName, TestContext.Current.CancellationToken);
        Assert.Equal("mod", File.ReadAllText(path));
        var rejected = version with { Files = [version.Files[0] with { Url = "https://example.com/test.jar" }] };
        await Assert.ThrowsAsync<LauncherException>(() => catalog.InstallAsync(rejected, _root.FullName,
            TestContext.Current.CancellationToken));
    }

    [Fact]
    public void ZipImportStripsMinecraftRootAndRejectsTraversal()
    {
        var archive = Path.Combine(_root.FullName, "instance.zip");
        using (var zip = ZipFile.Open(archive, ZipArchiveMode.Create))
        {
            var entry = zip.CreateEntry(".minecraft/options.txt");
            using var writer = new StreamWriter(entry.Open());
            writer.Write("video:1");
        }
        var destination = Path.Combine(_root.FullName, "destination");
        ModrinthPackImporter.ExtractZip(archive, destination);
        Assert.Equal("video:1", File.ReadAllText(Path.Combine(destination, "options.txt")));

        var invalid = Path.Combine(_root.FullName, "invalid.zip");
        using (var zip = ZipFile.Open(invalid, ZipArchiveMode.Create))
            zip.CreateEntry("nested/../../outside.txt");
        ModrinthPackImporter.ExtractZip(invalid, destination);
        Assert.False(File.Exists(Path.Combine(_root.FullName, "outside.txt")));
    }

    private static HttpResponseMessage Json(string text) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(text, Encoding.UTF8, "application/json")
    };

    private sealed class Handler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(respond(request));
    }
}
