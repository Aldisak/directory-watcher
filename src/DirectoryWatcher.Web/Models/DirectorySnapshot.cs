namespace DirectoryWatcher.Web.Models;

public sealed record DirectorySnapshot
{
    /// <summary>
    /// Absolute, normalized path of the directory the snapshot describes.
    /// </summary>
    public required string RootPath { get; init; }

    /// <summary>
    /// UTC timestamp at which the snapshot was captured.
    /// </summary>
    public required DateTime TakenAtUtc { get; init; }

    /// <summary>
    /// All files found under <see cref="RootPath"/> at capture time, identified by <see cref="FileEntry.RelativePath"/>.
    /// </summary>
    public List<FileEntry> Files { get; init; } = [];

    /// <summary>
    /// Relative paths of all subdirectories under <see cref="RootPath"/> at capture time.
    /// Used to detect directory removal across runs.
    /// </summary>
    public List<string> Directories { get; init; } = [];
}
