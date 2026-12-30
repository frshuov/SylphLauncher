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
        return File.Exists(path) ? path : throw new FileNotFoundException("找不到所选的 Java 可执行文件。", path);
    }

    internal void Validate()
    {
        if (MinimumMemoryMb < 0 || MaximumMemoryMb <= 0 || MinimumMemoryMb > MaximumMemoryMb)
            throw new ArgumentException("最大内存必须为正数，且不能小于初始内存。");
        if (Width <= 0 || Height <= 0)
            throw new ArgumentException("窗口宽度和高度必须为正数。");
        if (Port is < 1 or > 65535)
            throw new ArgumentException("端口范围为 1 至 65535。");
        if (Server.Trim().Length > 0 && Uri.CheckHostName(Server.Trim()) == UriHostNameType.Unknown)
            throw new ArgumentException("请只填写服务器域名或 IP 地址，端口单独填写。");
    }
}
