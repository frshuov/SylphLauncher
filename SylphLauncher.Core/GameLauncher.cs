using System.Diagnostics;
using System.Threading.Tasks.Dataflow;
using CmlLib.Core;
using CmlLib.Core.FileExtractors;
using CmlLib.Core.Files;
using CmlLib.Core.Installers;
using CmlLib.Core.ProcessBuilder;
using CmlLib.Core.Version;
using CmlLib.Core.VersionLoader;

namespace SylphLauncher.Core;

public sealed class GameLauncher(string gameDirectory)
{
    public string GameDirectory { get; } = Path.GetFullPath(gameDirectory);

    public string GetWorkingDirectory(string version, LaunchOptions options)
    {
        if (string.IsNullOrWhiteSpace(version) || version is "." or ".." ||
            version.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new LauncherException(LauncherError.InvalidVersion);

        if (!string.IsNullOrWhiteSpace(options.WorkingDirectory))
            return Path.GetFullPath(options.WorkingDirectory.Trim(), GameDirectory);
        return options.IsolateVersions ? Path.Combine(GameDirectory, "instances", version) : GameDirectory;
    }

    public IReadOnlyList<GameVersion> GetLocalVersions()
    {
        var loader = new LocalJsonVersionLoader(new MinecraftPath(GameDirectory));
        return loader.GetVersionNameAndPaths()
            .Select(entry => new GameVersion(entry.Item1, VersionKind.Custom, true))
            .OrderBy(version => version.Id)
            .ToArray();
    }

    public async Task<IReadOnlyList<GameVersion>> GetVersionsAsync(CancellationToken cancellationToken)
    {
        var launcher = new MinecraftLauncher(GameDirectory);
        var versions = await launcher.GetAllVersionsAsync(cancellationToken);
        var local = GetLocalVersions().Select(version => version.Id).ToHashSet();

        return versions.OrderByDescending(version => version.ReleaseTime)
            .Select(version => new GameVersion(version.Name, version.Type switch
            {
                "release" => VersionKind.Release,
                "snapshot" => VersionKind.Snapshot,
                "old_alpha" or "old_beta" => VersionKind.Historical,
                _ => VersionKind.Custom
            }, local.Contains(version.Name), version.Name == versions.LatestReleaseName,
                version.Name == versions.LatestSnapshotName))
            .ToArray();
    }

    private MinecraftLauncher CreateLauncher(bool localOnly)
    {
        var path = new MinecraftPath(GameDirectory);
        var parameters = MinecraftLauncherParameters.CreateDefault(path);
        parameters.GameInstaller = new ParallelGameInstaller(
            maxChecker: 4, maxDownloader: 8, boundedCapacity: DataflowBlockOptions.Unbounded, parameters.HttpClient);
        if (localOnly)
            parameters.VersionLoader = new LocalJsonVersionLoader(path);
        return new MinecraftLauncher(parameters);
    }

    private static async Task InstallFilesAsync(MinecraftLauncher launcher, IVersion game, string? javaPath,
        IProgress<double> progress, CancellationToken cancellationToken)
    {
        var files = new List<GameFile>();
        var versions = game.EnumerateToParent().ToArray();
        var java = launcher.FileExtractors.OfType<JavaFileExtractor>().Single();
        launcher.FileExtractors.Remove(java);
        if (javaPath == null)
        {
            var runtime = versions.FirstOrDefault(v => v.JavaVersion != null) ?? game;
            files.AddRange(await java.Extract(launcher.MinecraftPath, runtime, launcher.RulesContext, cancellationToken));
        }

        foreach (var version in versions)
            files.AddRange(await launcher.ExtractFiles(version, cancellationToken));

        var bytes = new SyncProgress<ByteProgress>(value =>
        {
            if (value.TotalBytes > 0)
                progress.Report((double)value.ProgressedBytes / value.TotalBytes);
        });
        await launcher.GameInstaller.Install(files, null, bytes, cancellationToken);
    }

    public async Task<string> InstallAsync(string version, LaunchOptions options, ModLoader? loader,
        IProgress<double> progress, CancellationToken cancellationToken)
    {
        if (loader != null && loader.GameVersion != version)
            throw new LauncherException(LauncherError.LoaderVersionMismatch);

        var javaPath = options.GetJavaPath();
        var launcher = CreateLauncher(localOnly: false);
        var game = await launcher.GetVersionAsync(version, cancellationToken);
        await InstallFilesAsync(launcher, game, javaPath, progress, cancellationToken);
        if (loader == null)
            return version;

        cancellationToken.ThrowIfCancellationRequested();
        javaPath ??= launcher.GetJavaPath(game) ?? launcher.GetDefaultJavaPath();
        var installedVersion = await loader.InstallAsync(launcher, javaPath, cancellationToken);
        cancellationToken.ThrowIfCancellationRequested();
        var local = CreateLauncher(localOnly: true);
        var profile = await local.GetVersionAsync(installedVersion, cancellationToken);
        await InstallFilesAsync(local, profile, javaPath, progress, cancellationToken);
        return installedVersion;
    }

    public async Task<Process> LaunchAsync(string version, GameAccount player, LaunchOptions options,
        bool localOnly, IProgress<double> progress, CancellationToken cancellationToken,
        QuickPlay? target = null, string? quickPlayLog = null, Action<string>? output = null)
    {
        if (player.IsOffline && (!localOnly || target?.Type is "multiplayer" or "realms" ||
                                 !string.IsNullOrWhiteSpace(options.Server)))
            throw new LauncherException(LauncherError.OfflineLaunchRestricted);
        if (player.IsDemo && (localOnly || target != null || HasCustomArguments(options)))
            throw new LauncherException(LauncherError.DemoLaunchRestricted);
        if (player.ExpiresOn <= DateTime.UtcNow)
            throw new LauncherException(LauncherError.SessionExpired);
        options.Validate();
        var javaPath = options.GetJavaPath();
        var launcher = CreateLauncher(localOnly);
        var directory = GetWorkingDirectory(version, options);
        if (player.IsDemo && (await launcher.GetAllVersionsAsync(cancellationToken)).LatestReleaseName != version)
            throw new LauncherException(LauncherError.DemoRequiresLatestRelease);
        var game = await launcher.GetVersionAsync(version, cancellationToken);
        if (!localOnly)
            await InstallFilesAsync(launcher, game, javaPath, progress, cancellationToken);

        javaPath ??= launcher.GetJavaPath(game) ?? launcher.GetDefaultJavaPath();
        if (!File.Exists(javaPath))
            throw new LauncherException(LauncherError.JavaNotFound, new FileNotFoundException(null, javaPath));
        var gameJar = launcher.MinecraftPath.GetVersionJarPath(game.MainJarId);
        if (!File.Exists(gameJar))
            throw new LauncherException(LauncherError.GameJarNotFound, new FileNotFoundException(null, gameJar));

        Directory.CreateDirectory(directory);
        if (player.ExpiresOn <= DateTime.UtcNow)
            throw new LauncherException(LauncherError.SessionExpired);
        var launch = BuildOptions(player, options, directory, javaPath, target, quickPlayLog);
        using var template = launcher.BuildProcess(game, launch);
        var start = template.StartInfo;
        if ((target?.Type == "singleplayer" && !start.Arguments.Contains("--quickPlaySingleplayer")) ||
            (target?.Type == "realms" && !start.Arguments.Contains("--quickPlayRealms")))
            throw new LauncherException(LauncherError.QuickPlayUnsupported);
        cancellationToken.ThrowIfCancellationRequested();
        start.UseShellExecute = false;
        start.CreateNoWindow = true;
        start.RedirectStandardOutput = start.RedirectStandardError = output != null;
        var process = Process.Start(start) ?? throw new LauncherException(LauncherError.JavaStartFailed);
        if (output != null)
        {
            var accessToken = player.Session.AccessToken;
            void Write(object sender, DataReceivedEventArgs e)
            {
                if (e.Data is not { } line) return;
                output(accessToken is { Length: > 8 } ? line.Replace(accessToken, "[redacted]") : line);
            }
            process.OutputDataReceived += Write;
            process.ErrorDataReceived += Write;
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
        }
        return process;
    }

    private static bool HasCustomArguments(LaunchOptions options) =>
        !string.IsNullOrWhiteSpace(options.Server) || !string.IsNullOrWhiteSpace(options.JavaPath) ||
        !string.IsNullOrWhiteSpace(options.JvmArguments) || !string.IsNullOrWhiteSpace(options.GameArguments);

    internal MLaunchOption BuildOptions(GameAccount player, LaunchOptions options, string directory,
        string javaPath, QuickPlay? target, string? quickPlayLog)
    {
        var launch = new MLaunchOption
        {
            Path = new MinecraftPath(GameDirectory) { BasePath = directory },
            Session = player.Session,
            ClientId = player.ClientId,
            IsDemo = player.IsDemo,
            QuickPlayPath = player.IsDemo ? null : quickPlayLog,
            GameLauncherName = "SylphLauncher",
            JavaPath = javaPath,
            MinimumRamMb = options.MinimumMemoryMb,
            MaximumRamMb = options.MaximumMemoryMb,
            ScreenWidth = options.Width,
            ScreenHeight = options.Height,
            FullScreen = options.FullScreen,
            ServerIp = options.Server.Trim(),
            ServerPort = options.Port
        };
        target?.Apply(launch);
        if (!string.IsNullOrWhiteSpace(options.JvmArguments))
            launch.ExtraJvmArguments = launch.ExtraJvmArguments.Append(MArgument.FromCommandLine(options.JvmArguments));
        if (!string.IsNullOrWhiteSpace(options.GameArguments))
            launch.ExtraGameArguments = [MArgument.FromCommandLine(options.GameArguments)];
        return launch;
    }
}
