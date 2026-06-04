using DirectoryWatcher.Web.Models;
using DirectoryWatcher.Web.Services;

namespace DirectoryWatcher.Tests;

internal sealed class InMemorySnapshotStore : ISnapshotStore
{
    private readonly Dictionary<string, DirectorySnapshot> _snapshots =
        new(StringComparer.OrdinalIgnoreCase);

    public Task<DirectorySnapshot?> LoadAsync(string rootPath, CancellationToken cancellationToken = default)
    {
        _snapshots.TryGetValue(rootPath, out var snapshot);
        return Task.FromResult(snapshot);
    }

    public Task SaveAsync(DirectorySnapshot snapshot, CancellationToken cancellationToken = default)
    {
        _snapshots[snapshot.RootPath] = snapshot;
        return Task.CompletedTask;
    }
}
