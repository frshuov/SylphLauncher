using System.IO.Compression;

namespace SylphLauncher.Core;

public static class WorldBackup
{
    public static BackupArchive[] List(string directory)
    {
        var folder = Path.Combine(directory, "backups");
        if (!Directory.Exists(folder)) return [];
        return Directory.EnumerateFiles(folder, "*.zip", SearchOption.TopDirectoryOnly)
            .Select(path => new FileInfo(path))
            .OrderByDescending(file => file.LastWriteTimeUtc)
            .Select(file => new BackupArchive(file.Name, file.FullName, file.Length, file.LastWriteTime))
            .ToArray();
    }

    public static async Task<string> CreateAsync(string directory, QuickPlay world, CancellationToken token)
    {
        if (world.Type != "singleplayer" || !world.IsValid())
            throw new LauncherException(LauncherError.InvalidQuickPlayTarget);
        var folder = Path.Combine(directory, "saves", world.Id);
        if (!File.Exists(Path.Combine(folder, "level.dat")) || File.GetAttributes(folder).HasFlag(FileAttributes.ReparsePoint))
            throw new LauncherException(LauncherError.InvalidQuickPlayTarget);

        var backups = Directory.CreateDirectory(Path.Combine(directory, "backups"));
        var destination = Path.Combine(backups.FullName, $"{world.Id}-{DateTime.Now:yyyyMMdd-HHmmss-fff}.zip");
        var temp = destination + ".part";
        var options = new EnumerationOptions
        {
            RecurseSubdirectories = true,
            IgnoreInaccessible = false,
            AttributesToSkip = FileAttributes.ReparsePoint
        };
        try
        {
            using (var zip = ZipFile.Open(temp, ZipArchiveMode.Create))
            {
                foreach (var path in Directory.EnumerateFiles(folder, "*", options))
                {
                    token.ThrowIfCancellationRequested();
                    var name = Path.GetRelativePath(folder, path).Replace(Path.DirectorySeparatorChar, '/');
                    if (name == "session.lock") continue;
                    var entry = zip.CreateEntry(name, CompressionLevel.Fastest);
                    await using var input = File.OpenRead(path);
                    await using var output = entry.Open();
                    await input.CopyToAsync(output, token);
                }
            }
            token.ThrowIfCancellationRequested();
            File.Move(temp, destination);
            return destination;
        }
        finally
        {
            File.Delete(temp);
        }
    }

    public static async Task RestoreAsync(string directory, BackupArchive backup, string worldId,
        CancellationToken token)
    {
        var backups = Path.GetFullPath(Path.Combine(directory, "backups"));
        var archive = Path.GetFullPath(backup.FullPath);
        if (!archive.StartsWith(backups + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ||
            !File.Exists(archive) || worldId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            worldId is "." or "..")
            throw new LauncherException(LauncherError.InvalidQuickPlayTarget);
        var world = Path.GetFullPath(Path.Combine(directory, "saves", worldId));
        Directory.CreateDirectory(world);
        using var zip = ZipFile.OpenRead(archive);
        foreach (var entry in zip.Entries)
        {
            token.ThrowIfCancellationRequested();
            if (entry.Length == 0 || entry.FullName.EndsWith("/", StringComparison.Ordinal)) continue;
            var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            if (relative.Split(Path.DirectorySeparatorChar).Any(part => part is "" or "." or ".."))
                throw new InvalidDataException("备份包含无效路径。");
            var target = Path.GetFullPath(Path.Combine(world, relative));
            if (!target.StartsWith(world + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("备份包含越界路径。");
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            await using var output = new FileStream(target, FileMode.Create, FileAccess.Write, FileShare.None);
            await using var input = entry.Open();
            await input.CopyToAsync(output, token);
        }
    }
}

public sealed record BackupArchive(string Name, string FullPath, long Size, DateTime LastModified)
{
    public string SizeText => Size switch
    {
        < 1024 * 1024 => $"{Size / 1024d:0.#} KiB",
        _ => $"{Size / 1024d / 1024d:0.#} MiB"
    };
}
