namespace SylphLauncher.Core;

public sealed class InstanceLayout(string root)
{
    public string Root { get; } = Path.GetFullPath(root);
    public string InstancesDirectory => Path.Combine(Root, "instances");

    public string GetInstanceDirectory(Guid id) =>
        Path.Combine(InstancesDirectory, id.ToString("N"), "minecraft");

    public string GetInstanceMetadataDirectory(Guid id) =>
        Path.Combine(InstancesDirectory, id.ToString("N"));

    public void Ensure(Guid id)
    {
        Directory.CreateDirectory(GetInstanceDirectory(id));
        Directory.CreateDirectory(Path.Combine(GetInstanceDirectory(id), "mods"));
        Directory.CreateDirectory(Path.Combine(GetInstanceDirectory(id), "saves"));
    }
}
