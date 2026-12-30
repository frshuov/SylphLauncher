namespace SylphLauncher.Core;

public sealed record LocalContent(string Name, string FullPath, long Size, DateTime LastModified,
    string? InstanceName = null)
{
    public string SizeText => Size switch
    {
        < 1024 => $"{Size} B",
        < 1024 * 1024 => $"{Size / 1024d:0.#} KiB",
        _ => $"{Size / 1024d / 1024d:0.#} MiB"
    };
}
