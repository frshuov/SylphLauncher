namespace SylphLauncher.Core;

public sealed class LocalMod
{
    private readonly string _path;
    public string Name { get; }
    public bool Enabled { get; }

    private LocalMod(string path)
    {
        _path = path;
        Enabled = path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase);
        Name = Path.GetFileName(Enabled ? path : Path.ChangeExtension(path, null));
    }

    public static LocalMod[] List(string gameDirectory)
    {
        var directory = Path.Combine(gameDirectory, "mods");
        if (!Directory.Exists(directory)) return [];
        return Directory.EnumerateFiles(directory)
            .Where(path => path.EndsWith(".jar", StringComparison.OrdinalIgnoreCase) ||
                           path.EndsWith(".jar.disabled", StringComparison.OrdinalIgnoreCase))
            .Select(path => new LocalMod(path))
            .OrderBy(mod => mod.Name, StringComparer.OrdinalIgnoreCase).ToArray();
    }

    public void Toggle()
    {
        var destination = Enabled ? _path + ".disabled" : Path.ChangeExtension(_path, null);
        File.Move(_path, destination);
    }
}
