using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using DirectoryWatcher.Web.Models;

namespace DirectoryWatcher.Web.Services;

public sealed class JsonSnapshotStore(IWebHostEnvironment env, ILogger<JsonSnapshotStore> logger) : ISnapshotStore
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    private readonly string _storeDirectory = EnsureStoreDirectory(env);
    private readonly ConcurrentDictionary<string, SemaphoreSlim> _locks = new(StringComparer.Ordinal);

    /// <inheritdoc />
    public async Task<DirectorySnapshot?> LoadAsync(string rootPath, CancellationToken cancellationToken = default)
    {
        var file = GetFilePath(rootPath);
        var gate = GetGate(file);

        await gate.WaitAsync(cancellationToken);
        try
        {
            return await ReadIfExistsAsync(file, rootPath, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    /// <inheritdoc />
    public async Task SaveAsync(DirectorySnapshot snapshot, CancellationToken cancellationToken = default)
    {
        var file = GetFilePath(snapshot.RootPath);
        var gate = GetGate(file);

        await gate.WaitAsync(cancellationToken);
        try
        {
            await WriteAsync(file, snapshot, cancellationToken);
        }
        finally
        {
            gate.Release();
        }
    }

    private async Task<DirectorySnapshot?> ReadIfExistsAsync(string file, string rootPath, CancellationToken cancellationToken)
    {
        if (!File.Exists(file))
        {
            return null;
        }

        await using var stream = File.OpenRead(file);
        var snapshot = await JsonSerializer.DeserializeAsync<DirectorySnapshot>(stream, JsonOptions, cancellationToken);
        logger.LogDebug("Loaded snapshot for {RootPath}", rootPath);
        return snapshot;
    }

    private async Task WriteAsync(string file, DirectorySnapshot snapshot, CancellationToken cancellationToken)
    {
        await using var stream = File.Create(file);
        await JsonSerializer.SerializeAsync(stream, snapshot, JsonOptions, cancellationToken);
        logger.LogDebug("Saved snapshot for {RootPath}", snapshot.RootPath);
    }

    private SemaphoreSlim GetGate(string file)
        => _locks.GetOrAdd(file, static _ => new SemaphoreSlim(1, 1));

    private string GetFilePath(string rootPath)
    {
        var normalized = Path.GetFullPath(rootPath)
            .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var key = Encoding.UTF8.GetBytes(normalized.ToLowerInvariant());
        return Path.Combine(_storeDirectory, $"{Convert.ToHexString(SHA256.HashData(key))}.json");
    }

    private static string EnsureStoreDirectory(IWebHostEnvironment env)
    {
        var dir = Path.Combine(env.ContentRootPath, "App_Data", "snapshots");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
