namespace SylphLauncher.Core;

public enum VersionKind
{
    Release,
    Snapshot,
    Historical,
    Custom
}

public sealed record GameVersion(string Id, VersionKind Kind, bool IsLocal);
