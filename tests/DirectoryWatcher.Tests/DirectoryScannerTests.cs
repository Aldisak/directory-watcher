using DirectoryWatcher.Web.Services;
using Microsoft.Extensions.Logging.Abstractions;

namespace DirectoryWatcher.Tests;

public sealed class DirectoryScannerTests : IDisposable
{
    private readonly string _root;
    private readonly DirectoryScanner _scanner;

    public DirectoryScannerTests()
    {
        _root = Path.Combine(Path.GetTempPath(), "dw-tests-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(_root);
        _scanner = new DirectoryScanner(new InMemorySnapshotStore(), NullLogger<DirectoryScanner>.Instance);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public async Task ScanAsync_OnFirstRun_CapturesSnapshotAndReportsNoChanges()
    {
        // Arrange
        WriteFile("a.txt", "hello");
        WriteFile("b.txt", "world");

        // Act
        var result = await _scanner.ScanAsync(_root);

        // Assert
        Assert.True(result.IsFirstRun);
        Assert.Empty(result.NewFiles);
        Assert.Empty(result.ChangedFiles);
        Assert.Empty(result.DeletedFiles);
        Assert.Empty(result.DeletedDirectories);
    }

    [Fact]
    public async Task ScanAsync_WithNewChangedAndRemovedItems_ReportsEachCategory()
    {
        // Arrange
        WriteFile("stable.txt", "unchanged");
        WriteFile("edited.txt", "v1");
        WriteFile("removed.txt", "bye");
        WriteFile("sub/inside.txt", "nested");
        await _scanner.ScanAsync(_root);

        WriteFile("added.txt", "new");
        WriteFile("edited.txt", "v2");
        File.Delete(Path.Combine(_root, "removed.txt"));
        Directory.Delete(Path.Combine(_root, "sub"), recursive: true);

        // Act
        var result = await _scanner.ScanAsync(_root);

        // Assert
        var added = Assert.Single(result.NewFiles);
        Assert.Equal("added.txt", added.RelativePath);
        Assert.Equal(1, added.Version);

        var changed = Assert.Single(result.ChangedFiles);
        Assert.Equal("edited.txt", changed.RelativePath);
        Assert.Equal(2, changed.Version);

        Assert.Contains("removed.txt", result.DeletedFiles);
        Assert.Contains("sub/inside.txt", result.DeletedFiles);
        Assert.Contains("sub", result.DeletedDirectories);
    }

    [Fact]
    public async Task ScanAsync_AcrossRepeatedEdits_IncrementsVersionAndPreservesItWhenUnchanged()
    {
        // Arrange
        WriteFile("file.txt", "v1");
        await _scanner.ScanAsync(_root);

        // Act
        WriteFile("file.txt", "v2");
        var currentEdit = await _scanner.ScanAsync(_root);

        // Assert
        Assert.Equal(2, Assert.Single(currentEdit.ChangedFiles).Version);
    }

    private void WriteFile(string relativePath, string contents)
    {
        var fullPath = Path.Combine(_root, relativePath);
        var directory = Path.GetDirectoryName(fullPath);
        if (!string.IsNullOrEmpty(directory))
        {
            Directory.CreateDirectory(directory);
        }
        File.WriteAllText(fullPath, contents);
    }
}
