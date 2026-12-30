namespace SylphLauncher.Core;

public sealed class LaunchOptions
{
    public string WorkingDirectory { get; set; } = "";
    public string JavaPath { get; set; } = "";
    public int MinimumMemoryMb { get; set; }
    public int MaximumMemoryMb { get; set; } = 4096;
    public int Width { get; set; } = 1280;
    public int Height { get; set; } = 720;
    public bool FullScreen { get; set; }
    public bool IsolateVersions { get; set; }
    public string JvmArguments { get; set; } = "";
    public string GameArguments { get; set; } = "";
    public string Server { get; set; } = "";
    public int Port { get; set; } = 25565;

    public LaunchOptions Copy() => (LaunchOptions)MemberwiseClone();

    internal string? GetJavaPath()
    {
        if (string.IsNullOrWhiteSpace(JavaPath))
            return null;

        var path = Path.GetFullPath(JavaPath.Trim());
        if (!File.Exists(path))
            throw new LauncherException(LauncherError.SelectedJavaNotFound, new FileNotFoundException(null, path));
        return path;
    }

    internal void Validate()
    {
        if (MinimumMemoryMb < 0 || MaximumMemoryMb <= 0 || MinimumMemoryMb > MaximumMemoryMb)
            throw new LauncherException(LauncherError.InvalidMemory);
        if (Width <= 0 || Height <= 0)
            throw new LauncherException(LauncherError.InvalidResolution);
        if (Port is < 1 or > 65535)
            throw new LauncherException(LauncherError.InvalidPort);
        if (Server.Trim().Length > 0 && Uri.CheckHostName(Server.Trim()) == UriHostNameType.Unknown)
            throw new LauncherException(LauncherError.InvalidServer);
    }
}
