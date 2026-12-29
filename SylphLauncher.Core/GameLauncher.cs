using System.Diagnostics;
using System.Threading.Tasks.Dataflow;
using CmlLib.Core;
using CmlLib.Core.Auth;
using CmlLib.Core.Installers;
using CmlLib.Core.ProcessBuilder;

namespace SylphLauncher.Core;

public sealed class GameLauncher
{
    private readonly MinecraftLauncher _launcher;

    public GameLauncher(string gameDirectory)
    {
        var path = new MinecraftPath(Path.GetFullPath(gameDirectory));
        var parameters = MinecraftLauncherParameters.CreateDefault(path);
        parameters.GameInstaller = new ParallelGameInstaller(
            maxChecker: 4, maxDownloader: 8, boundedCapacity: DataflowBlockOptions.Unbounded, parameters.HttpClient);
        _launcher = new MinecraftLauncher(parameters);
    }

    public async Task<IReadOnlyList<string>> GetReleasesAsync(CancellationToken cancellationToken = default)
    {
        var versions = await _launcher.GetAllVersionsAsync(cancellationToken);
        return versions
            .Where(version => version.Type == "release")
            .OrderByDescending(version => version.ReleaseTime)
            .Select(version => version.Name)
            .ToArray();
    }

    public async Task<Process> LaunchAsync(
        string version,
        OfflinePlayer player,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        var session = MSession.CreateOfflineSession(player.Name);
        session.UUID = player.Id.ToString("N");
        var options = new MLaunchOption { Session = session, GameLauncherName = "SylphLauncher" };
        var byteProgress = new SyncProgress<ByteProgress>(value =>
        {
            if (value.TotalBytes > 0)
                progress?.Report((double)value.ProgressedBytes / value.TotalBytes);
        });

        using var game = await _launcher.InstallAndBuildProcessAsync(
            version, options, null, byteProgress, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        return Process.Start(game.StartInfo) ?? throw new InvalidOperationException("无法启动 Java 进程。");
    }
}
