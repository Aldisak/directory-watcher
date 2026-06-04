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

| Layer | Type | Purpose |
|---|---|---|
| Model | `FileEntry`, `DirectorySnapshot`, `ScanResult` | Snapshot and diff data structures. |
| Persistence | `JsonSnapshotStore` | Saves each snapshot as JSON to `App_Data/snapshots/<sha256-of-path>.json`. One analyzed path = one file. Serializes concurrent access per path with a `SemaphoreSlim`. |
| Logic | `DirectoryScanner` | Recursively walks the directory, computes the SHA-256 of each file, diffs against the previous snapshot, and updates versions. |
| UI | `HomeController` + `Views/Home/Index.cshtml` | Form with a textbox and a button, plus the categorized result output. |

Content-change detection is based on **SHA-256 hashing**, so a file
with identical contents is *not* reported as changed even if its
`mtime` differs. Paths are stored relative to the analyzed root and
compared case-insensitively (matching the default behavior of
macOS/Windows filesystems).

## Design decisions

- **SHA-256 over mtime alone.** Content hashing is the only reliable
  way to detect actual change; mtime can be set independently by tools
  or restore operations. For performance, the scanner short-circuits
  the SHA-256 read when both the file's `Size` and `LastModifiedUtc`
  match the previous snapshot — so unchanged files cost one stat() call
  instead of a full read.
- **JSON files instead of a database.** The assignment forbids a DB,
  but the choice also has design merit at this size: one JSON per
  analyzed path keeps the failure mode obvious (delete the file to
  reset that directory's history), keeps the snapshot human-readable,
  and avoids schema migrations.
- **Full snapshot per scan instead of a delta log.** The snapshot
  *is* the state; we never need to replay deltas. A delta log only
  pays off when historical queries are required — the assignment
  doesn't ask for that.
- **Case-insensitive relative paths.** Matches default APFS/NTFS
  semantics. A Linux deployment with a case-sensitive root would want
  ordinal comparison; this is called out in *Limitations*.
- **`required` on identity-bearing properties.** `FileEntry.RelativePath`,
  `ContentHash`, `Size`, `LastModifiedUtc` are `required` because a
  default value would be meaningless. `Version` keeps `set` because
  the scanner bumps it after construction.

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

## Limitations

- **Full hashing on initial detection.** SHA-256 is computed once per
  file the first time it is seen (and again whenever size/mtime
  change). Within the assignment's limits (≤100 files × ≤50 MB) the
  cost is acceptable; for much larger trees a streaming or
  block-level hash would be considered.
- **mtime + size short-circuit can miss tampered files.** If an
  attacker (or a buggy tool) edits a file in place *and* preserves
  both `Size` and `LastModifiedUtc`, the scanner will not detect the
  change. Forcing a full rehash means deleting the snapshot file or
  `touch`ing the affected file.
- **Permissions.** If the app cannot read every file under the
  directory, the scan throws. Inaccessible files are intentionally
  not silently skipped, so the user is aware of the problem.
- **Persistence location.** Snapshots live next to the app in
  `App_Data/`. Deploying to a read-only container would require
  routing the storage path through configuration.