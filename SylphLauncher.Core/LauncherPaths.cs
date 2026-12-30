namespace SylphLauncher.Core;

public static class LauncherPaths
{
    public static string? FindOfficialDirectory()
    {
        var candidates = OperatingSystem.IsWindows()
            ? new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), ".minecraft") }
            : OperatingSystem.IsMacOS()
                ? new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Library/Application Support/minecraft") }
                : new[] { Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".minecraft") };

        return candidates.FirstOrDefault(Directory.Exists);
    }

    public static string DefaultManagedRoot =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SylphLauncher");
}
