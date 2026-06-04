using System.Diagnostics;
using System.Diagnostics.CodeAnalysis;
using System.Security.Cryptography;
using DirectoryWatcher.Web.Models;

namespace DirectoryWatcher.Web.Services;

public sealed class DirectoryScanner(ISnapshotStore store, ILogger<DirectoryScanner> logger) : IDirectoryScanner
{
    /// <inheritdoc />
    public async Task<ScanResult> ScanAsync(string path, CancellationToken cancellationToken = default)
    {
        var (fullPath, error) = ValidatePath(path);
        if (error is not null)
        {
            return error;
        }
        return await ExecuteScanAsync(fullPath!, cancellationToken);
    }

    private async Task<ScanResult> ExecuteScanAsync(string fullPath, CancellationToken cancellationToken)
    {
        logger.LogInformation("Scan started: {Path}", fullPath);
        var stopwatch = Stopwatch.StartNew();

        var previous = await store.LoadAsync(fullPath, cancellationToken);
        var previousByPath = IndexByPath(previous);
        var currentFiles = await BuildCurrentFileEntriesAsync(fullPath, previousByPath, cancellationToken);
        var currentDirectories = EnumerateRelativeDirectories(fullPath);

        var result = CreateResult(fullPath, previous);
        var snapshot = CreateSnapshot(fullPath, result.ScannedAtUtc, currentDirectories);
        PopulateDiff(previous, previousByPath, currentFiles, result, snapshot);

        await store.SaveAsync(snapshot, cancellationToken);
        LogFinished(result, snapshot.Files.Count, stopwatch.ElapsedMilliseconds);
        return result;
    }

    private (string? fullPath, ScanResult? error) ValidatePath(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return (null, RejectEmpty());
        }

        var (fullPath, normalizationError) = NormalizePath(path);
        if (normalizationError is not null)
        {
            return (null, normalizationError);
        }

        if (!Directory.Exists(fullPath))
        {
            return (null, RejectMissing(fullPath!));
        }
        return (fullPath, null);
    }

    private (string? fullPath, ScanResult? error) NormalizePath(string path)
    {
        try
        {
            return (Path.GetFullPath(path), null);
        }
        catch (Exception ex)
        {
            return (null, RejectInvalid(path, ex));
        }
    }

    private ScanResult RejectEmpty()
    {
        logger.LogWarning("Scan rejected: empty path");
        return new ScanResult { Error = "Please enter a directory path." };
    }

    private ScanResult RejectInvalid(string path, Exception ex)
    {
        logger.LogWarning(ex, "Scan rejected: invalid path {Path}", path);
        return new ScanResult { Path = path, Error = $"Invalid path: {ex.Message}" };
    }

    private ScanResult RejectMissing(string fullPath)
    {
        logger.LogWarning("Scan rejected: directory does not exist: {Path}", fullPath);
        return new ScanResult { Path = fullPath, Error = $"Directory '{fullPath}' does not exist." };
    }

    private static ScanResult CreateResult(string fullPath, DirectorySnapshot? previous)
        => new()
        {
            Path = fullPath,
            HasRun = true,
            IsFirstRun = previous is null,
            ScannedAtUtc = DateTime.UtcNow,
        };

    private static DirectorySnapshot CreateSnapshot(string rootPath, DateTime takenAtUtc, List<string> directories)
        => new()
        {
            RootPath = rootPath,
            TakenAtUtc = takenAtUtc,
            Directories = directories,
        };

    private static IReadOnlyDictionary<string, FileEntry>? IndexByPath(DirectorySnapshot? snapshot)
        => snapshot?.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase);

    private static async Task<Dictionary<string, FileEntry>> BuildCurrentFileEntriesAsync(
        string rootPath,
        IReadOnlyDictionary<string, FileEntry>? previousByPath,
        CancellationToken cancellationToken)
    {
        var entries = new Dictionary<string, FileEntry>(StringComparer.OrdinalIgnoreCase);
        foreach (var file in Directory.EnumerateFiles(rootPath, "*", SearchOption.AllDirectories))
        {
            cancellationToken.ThrowIfCancellationRequested();
            var entry = await CreateEntryAsync(rootPath, file, previousByPath, cancellationToken);
            entries[entry.RelativePath] = entry;
        }
        return entries;
    }

    private static async Task<FileEntry> CreateEntryAsync(
        string rootPath, string filePath,
        IReadOnlyDictionary<string, FileEntry>? previousByPath,
        CancellationToken cancellationToken)
    {
        var info = new FileInfo(filePath);
        var relativePath = Path.GetRelativePath(rootPath, filePath).Replace('\\', '/');
        var hash = await ResolveHashAsync(filePath, info, relativePath, previousByPath, cancellationToken);

        return new FileEntry
        {
            RelativePath = relativePath,
            ContentHash = hash,
            Size = info.Length,
            LastModifiedUtc = info.LastWriteTimeUtc,
        };
    }

    /// <summary>
    /// Reuses the previous SHA-256 if size + mtime both match. Trade-off documented in README.
    /// </summary>
    private static Task<string> ResolveHashAsync(
        string filePath, FileInfo info, string relativePath,
        IReadOnlyDictionary<string, FileEntry>? previousByPath,
        CancellationToken cancellationToken)
    {
        if (TryReuseHash(relativePath, info, previousByPath, out var cached))
        {
            return Task.FromResult(cached);
        }
        return ComputeFileHashAsync(filePath, cancellationToken);
    }

    private static bool TryReuseHash(
        string relativePath, FileInfo info,
        IReadOnlyDictionary<string, FileEntry>? previousByPath,
        [NotNullWhen(true)] out string? cached)
    {
        if (previousByPath is not null
            && previousByPath.TryGetValue(relativePath, out var prev)
            && prev.Size == info.Length
            && prev.LastModifiedUtc == info.LastWriteTimeUtc)
        {
            cached = prev.ContentHash;
            return true;
        }
        cached = null;
        return false;
    }

    private static async Task<string> ComputeFileHashAsync(string filePath, CancellationToken cancellationToken)
    {
        await using var stream = File.OpenRead(filePath);
        using var sha = SHA256.Create();
        var hash = await sha.ComputeHashAsync(stream, cancellationToken);
        return Convert.ToHexString(hash);
    }

    private static List<string> EnumerateRelativeDirectories(string rootPath)
    {
        return
        [
            .. Directory.EnumerateDirectories(rootPath, "*", SearchOption.AllDirectories)
                .Select(d => Path.GetRelativePath(rootPath, d).Replace('\\', '/'))
                .OrderBy(d => d, StringComparer.OrdinalIgnoreCase)
        ];
    }

    private static void PopulateDiff(
        DirectorySnapshot? previous,
        IReadOnlyDictionary<string, FileEntry>? previousByPath,
        IReadOnlyDictionary<string, FileEntry> currentFiles,
        ScanResult result,
        DirectorySnapshot snapshot)
    {
        if (previous is null)
        {
            CaptureFirstRun(currentFiles, snapshot);
            return;
        }
        ClassifyCurrentFiles(previousByPath!, currentFiles, result, snapshot);
        FindDeletedFiles(previous, currentFiles, result);
        FindDeletedDirectories(previous, snapshot.Directories, result);
    }

    private static void CaptureFirstRun(
        IReadOnlyDictionary<string, FileEntry> currentFiles, DirectorySnapshot snapshot)
    {
        foreach (var entry in SortedByPath(currentFiles.Values))
        {
            entry.Version = 1;
            snapshot.Files.Add(entry);
        }
    }

    private static void ClassifyCurrentFiles(
        IReadOnlyDictionary<string, FileEntry> previousByPath,
        IReadOnlyDictionary<string, FileEntry> currentFiles,
        ScanResult result,
        DirectorySnapshot snapshot)
    {
        foreach (var current in SortedByPath(currentFiles.Values))
        {
            ClassifyFile(current, previousByPath, result);
            snapshot.Files.Add(current);
        }
    }

    private static void ClassifyFile(
        FileEntry current,
        IReadOnlyDictionary<string, FileEntry> previousByPath,
        ScanResult result)
    {
        if (!previousByPath.TryGetValue(current.RelativePath, out var prev))
        {
            current.Version = 1;
            result.NewFiles.Add(current);
            return;
        }

        var sameContent = string.Equals(prev.ContentHash, current.ContentHash, StringComparison.OrdinalIgnoreCase);
        current.Version = sameContent ? prev.Version : prev.Version + 1;
        (sameContent ? result.UnchangedFiles : result.ChangedFiles).Add(current);
    }

    private static void FindDeletedFiles(
        DirectorySnapshot previous,
        IReadOnlyDictionary<string, FileEntry> currentFiles,
        ScanResult result)
    {
        foreach (var prev in SortedByPath(previous.Files))
        {
            if (!currentFiles.ContainsKey(prev.RelativePath))
            {
                result.DeletedFiles.Add(prev.RelativePath);
            }
        }
    }

    private static void FindDeletedDirectories(
        DirectorySnapshot previous,
        IReadOnlyList<string> currentDirectories,
        ScanResult result)
    {
        var current = new HashSet<string>(currentDirectories, StringComparer.OrdinalIgnoreCase);
        foreach (var dir in previous.Directories.OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            if (!current.Contains(dir))
            {
                result.DeletedDirectories.Add(dir);
            }
        }
    }

    private static IEnumerable<FileEntry> SortedByPath(IEnumerable<FileEntry> entries)
        => entries.OrderBy(e => e.RelativePath, StringComparer.OrdinalIgnoreCase);

    private void LogFinished(ScanResult result, int totalFiles, long elapsedMs)
    {
        if (result.IsFirstRun)
        {
            logger.LogInformation(
                "Scan finished (first run): {Path} files={Files} elapsed={ElapsedMs}ms",
                result.Path, totalFiles, elapsedMs);
            return;
        }
        logger.LogInformation(
            "Scan finished: {Path} new={New} changed={Changed} deletedFiles={DeletedFiles} deletedDirs={DeletedDirs} elapsed={ElapsedMs}ms",
            result.Path, result.NewFiles.Count, result.ChangedFiles.Count,
            result.DeletedFiles.Count, result.DeletedDirectories.Count, elapsedMs);
    }
}
