namespace DirectoryWatcher.Web.Models;

public sealed record ScanResult
{
    /// <summary>
    /// Absolute, normalized path that was analyzed. Empty when the user has not submitted a scan yet.
    /// </summary>
    public string Path { get; init; } = string.Empty;

    /// <summary>
    /// True when this result reflects an actual scan; the view uses it to switch between the empty and the results state.
    /// </summary>
    public bool HasRun { get; init; }

    /// <summary>
    /// True when no previous snapshot existed for <see cref="Path"/>. The change lists are empty on a first run.
    /// </summary>
    public bool IsFirstRun { get; init; }

    /// <summary>
    /// UTC timestamp at which the scan was performed.
    /// </summary>
    public DateTime ScannedAtUtc { get; init; }

    /// <summary>
    /// Files present now but absent from the previous snapshot. Their <see cref="FileEntry.Version"/> is 1.
    /// </summary>
    public List<FileEntry> NewFiles { get; init; } = [];

    /// <summary>
    /// Files whose content hash differs from the previous snapshot.
    /// Their <see cref="FileEntry.Version"/> has been incremented by one.
    /// </summary>
    public List<FileEntry> ChangedFiles { get; init; } = [];

    /// <summary>
    /// Relative paths of files that were present in the previous snapshot but no longer exist.
    /// </summary>
    public List<string> DeletedFiles { get; init; } = [];

    /// <summary>
    /// Relative paths of subdirectories that were present in the previous snapshot but no longer exist.
    /// </summary>
    public List<string> DeletedDirectories { get; init; } = [];

    /// <summary>
    /// Files present in both snapshots with identical content; their version is preserved.
    /// </summary>
    public List<FileEntry> UnchangedFiles { get; init; } = [];

    /// <summary>
    /// Human-readable error message when the scan could not be performed (for example, an empty or invalid path). Null on success.
    /// </summary>
    public string? Error { get; init; }
}
