namespace DirectoryWatcher.Web.Models;

public sealed record FileEntry
{
    /// <summary>
    /// Path relative to the analyzed directory root, normalized to forward slashes.
    /// </summary>
    public required string RelativePath { get; init; }

    /// <summary>
    /// SHA-256 hash of the file's content as an uppercase hex string.
    /// </summary>
    public required string ContentHash { get; init; }

    /// <summary>
    /// Current version of the file. Starts at 1 and is incremented each time the content changes.
    /// </summary>
    public int Version { get; set; } = 1;

    /// <summary>
    /// File size in bytes at the moment of the snapshot.
    /// </summary>
    public required long Size { get; init; }

    /// <summary>
    /// Last write time in UTC at the moment of the snapshot.
    /// </summary>
    public required DateTime LastModifiedUtc { get; init; }
}
