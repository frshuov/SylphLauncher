namespace SylphLauncher.Core;

public sealed record LocalWorldEntry(string Name, string Directory, string InstanceName, Guid InstanceId)
{
    public string Id => Name;
    public QuickPlay QuickPlay => new("singleplayer", Name, Name);
}
