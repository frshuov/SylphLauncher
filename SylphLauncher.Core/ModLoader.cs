using CmlLib.Core;
using CmlLib.Core.Installer.Forge;
using CmlLib.Core.Installer.Forge.Versions;
using CmlLib.Core.Installer.NeoForge;
using CmlLib.Core.ModLoaders.FabricMC;
using CmlLib.Core.ModLoaders.QuiltMC;

namespace SylphLauncher.Core;

public enum LoaderType
{
    Fabric,
    Quilt,
    Forge,
    NeoForge
}

public sealed class ModLoader
{
    private static readonly HttpClient Http = new();
    private readonly ForgeVersion? _forge;

    public LoaderType Type { get; }
    public string GameVersion { get; }
    public string Version { get; }

    private ModLoader(LoaderType type, string gameVersion, string version, ForgeVersion? forge = null)
    {
        Type = type;
        GameVersion = gameVersion;
        Version = version;
        _forge = forge;
    }

    public static async Task<IReadOnlyList<ModLoader>> GetVersionsAsync(
        LoaderType type, string gameVersion, CancellationToken cancellationToken)
    {
        switch (type)
        {
            case LoaderType.Fabric:
                var fabric = await new FabricInstaller(Http).GetLoaders(gameVersion).WaitAsync(cancellationToken);
                return fabric.Where(v => !string.IsNullOrWhiteSpace(v.Version)).OrderByDescending(v => v.Stable)
                    .Select(v => new ModLoader(type, gameVersion, v.Version!)).ToArray();
            case LoaderType.Quilt:
                var quilt = await new QuiltInstaller(Http).GetLoaders(gameVersion).WaitAsync(cancellationToken);
                return quilt.Where(v => !string.IsNullOrWhiteSpace(v.Version)).OrderByDescending(v => v.Stable)
                    .Select(v => new ModLoader(type, gameVersion, v.Version!)).ToArray();
            case LoaderType.Forge:
                var forge = await new ForgeVersionLoader(Http).GetForgeVersions(gameVersion).WaitAsync(cancellationToken);
                return forge.OrderByDescending(v => v.IsRecommendedVersion)
                    .Select(v => new ModLoader(type, gameVersion, v.ForgeVersionName, v)).ToArray();
            case LoaderType.NeoForge:
                var neo = await new NeoForgeVersionLoader(Http).GetNeoForgeVersions(gameVersion).WaitAsync(cancellationToken);
                return neo.Select(v => new ModLoader(type, gameVersion, v.NeoForgeVersionName)).ToArray();
            default:
                throw new ArgumentOutOfRangeException(nameof(type));
        }
    }

    internal async Task<string> InstallAsync(MinecraftLauncher launcher, string? javaPath,
        CancellationToken cancellationToken)
    {
        var path = launcher.MinecraftPath;
        if (Type == LoaderType.Fabric)
            return await new FabricInstaller(Http).Install(GameVersion, Version, path);
        if (Type == LoaderType.Quilt)
            return await new QuiltInstaller(Http).Install(GameVersion, Version, path);

        var options = new ForgeInstallOptions
        {
            JavaPath = javaPath,
            RulesContext = launcher.RulesContext,
            RulesEvaluator = launcher.RulesEvaluator,
            CancellationToken = cancellationToken
        };
        if (Type == LoaderType.NeoForge)
            return await new NeoForgeInstaller(launcher, Http).Install(GameVersion, Version, options);

        var installer = new ForgeInstallerVersionMapper().CreateInstaller(_forge!);
        await installer.Install(path, launcher.GameInstaller, options);
        return installer.VersionName;
    }

    public override string ToString() => Version;
}
