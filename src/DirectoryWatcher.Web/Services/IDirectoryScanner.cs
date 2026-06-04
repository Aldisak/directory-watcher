using DirectoryWatcher.Web.Models;

namespace DirectoryWatcher.Web.Services;

public interface IDirectoryScanner
{
    /// <summary>
    /// Scans <paramref name="path"/>, diffs it against the previously stored snapshot (if any), updates per-file
    /// versions for changed files, and persists the new snapshot.
    /// </summary>
    /// <param name="path">Directory path to analyze. May be absolute or relative; it is normalized internally.</param>
    /// <param name="cancellationToken">Token used to cancel the scan.</param>
    /// <returns>The scan result with the lists of new, changed, and removed entries, or an error message on failure.</returns>
    Task<ScanResult> ScanAsync(string path, CancellationToken cancellationToken = default);
}
