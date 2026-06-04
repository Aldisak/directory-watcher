using DirectoryWatcher.Web.Models;

namespace DirectoryWatcher.Web.Services;

public interface ISnapshotStore
{
    /// <summary>
    /// Loads the previously stored snapshot for <paramref name="rootPath"/>, or returns <c>null</c> if none exists yet.
    /// </summary>
    /// <param name="rootPath">Absolute, normalized directory path used as the snapshot's identity.</param>
    /// <param name="cancellationToken">Token used to cancel the load.</param>
    Task<DirectorySnapshot?> LoadAsync(string rootPath, CancellationToken cancellationToken = default);

    /// <summary>
    /// Persists <paramref name="snapshot"/>, replacing any previous snapshot stored for the same <see cref="DirectorySnapshot.RootPath"/>.
    /// </summary>
    /// <param name="snapshot">Snapshot to store.</param>
    /// <param name="cancellationToken">Token used to cancel the save.</param>
    Task SaveAsync(DirectorySnapshot snapshot, CancellationToken cancellationToken = default);
}
