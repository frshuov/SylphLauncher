using System.IO.Compression;

namespace SylphLauncher.Core;

public static class WorldBackup
{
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
}
