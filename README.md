# DirectoryWatcher

ASP.NET Core MVC application that detects changes in a local directory
between manual runs. It meets the assignment — the user triggers each
analysis from the UI by clicking a button, and no database is used.

## Run

```bash
dotnet run --project src/DirectoryWatcher.Web
```

The app listens on the URL printed to the console (e.g.
`http://localhost:5xxx`). In Rider, open `DirectoryWatcher.slnx` and use
the standard *Run* button.

## How to use

1. Type an absolute path to a directory into the text box.
2. Click **Run analysis**.
3. On the first run for that path, the app only stores a snapshot — every
   file gets version 1.
4. On subsequent runs against the same path, the result lists:
    - **New files** — version 1.
    - **Changed files** (content changed) — previous version + 1.
    - **Deleted files** and **deleted subdirectories**.

## Architecture

| Layer       | Type                                           | Purpose                                                                                                                                                                |
|-------------|------------------------------------------------|------------------------------------------------------------------------------------------------------------------------------------------------------------------------|
| Model       | `FileEntry`, `DirectorySnapshot`, `ScanResult` | Snapshot and diff data structures.                                                                                                                                     |
| Persistence | `JsonSnapshotStore`                            | Saves each snapshot as JSON to `App_Data/snapshots/<sha256-of-path>.json`. One analyzed path = one file. Serializes concurrent access per path with a `SemaphoreSlim`. |
| Logic       | `DirectoryScanner`                             | Recursively walks the directory, computes the SHA-256 of each file, diffs against the previous snapshot, and updates versions.                                         |
| UI          | `HomeController` + `Views/Home/Index.cshtml`   | Form with a textbox and a button, plus the categorized result output.                                                                                                  |

## Tests

`dotnet test` runs three xUnit tests targeting the spec's core
behaviour:

1. **First run** — snapshot is captured, nothing is reported.
2. **Second run** — new / changed / deleted file / deleted subdirectory
   are all detected in one scan, with version 1 for new and bumped
   version for changed.
3. **Versioning** — version increments on every change and is preserved
   across scans where the file is untouched.

The tests use a real `DirectoryScanner` against a fresh temp directory
plus an in-memory `ISnapshotStore` fake — fast, deterministic, and
exercising the actual file-system code path.