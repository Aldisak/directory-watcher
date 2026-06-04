## Limitations

- **Permissions** If the app cannot read every file under the
  directory, the scan throws. Inaccessible files are intentionally
  not silently skipped, so the user is aware of the problem.
- **Persistence location** Snapshots live next to the app in
  `App_Data/`. Deploying to a read-only container would require
  routing the storage path through configuration.