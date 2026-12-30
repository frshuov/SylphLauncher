namespace SylphLauncher.Core;

public static class JavaDiscovery
{
    public static IReadOnlyList<string> Find(string gameDirectory)
    {
        var homes = new List<string> { Path.Combine(gameDirectory, "runtime") };
        if (OperatingSystem.IsWindows())
        {
            var programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            foreach (var vendor in new[] { "Java", "Eclipse Adoptium", "Microsoft", "Zulu", "BellSoft", "Amazon Corretto" })
                homes.Add(Path.Combine(programs, vendor));
        }
        else
        {
            homes.Add("/usr/lib/jvm");
            homes.Add("/Library/Java/JavaVirtualMachines");
        }

        var bins = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).ToList();
        if (Environment.GetEnvironmentVariable("JAVA_HOME") is { Length: > 0 } home)
            bins.Add(Path.Combine(home, "bin"));

        var options = new EnumerationOptions { IgnoreInaccessible = true };
        foreach (var root in homes.Where(Directory.Exists))
        {
            var directories = Directory.EnumerateDirectories(root, "*", options);
            if (root == homes[0])
                directories = directories.SelectMany(platform => Directory.EnumerateDirectories(platform, "*", options));
            foreach (var directory in directories)
            {
                bins.Add(Path.Combine(directory, "bin"));
                if (OperatingSystem.IsMacOS())
                    bins.Add(Path.Combine(directory, "Contents", "Home", "bin"));
            }
        }
        return bins.Where(Path.IsPathFullyQualified)
            .Select(bin => Path.Combine(bin, OperatingSystem.IsWindows() ? "java.exe" : "java"))
            .Where(File.Exists)
            .Distinct(OperatingSystem.IsWindows() ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal)
            .Order().ToArray();
    }
}
