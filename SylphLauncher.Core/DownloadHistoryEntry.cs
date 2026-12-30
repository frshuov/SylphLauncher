namespace SylphLauncher.Core;

public sealed record DownloadHistoryEntry(
    string Title,
    string Status,
    DateTimeOffset Started,
    DateTimeOffset Finished,
    string? Detail = null);
