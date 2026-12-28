# SQLite storage

Keep the user's data in a local database, change its shape over time without breaking existing
installs, and let people back it up and restore it. It is built on
[sqlite-net](https://github.com/praeclarum/sqlite-net) (`sqlite-net-e` + `SourceGear.sqlite3`).

The code is in `src/AppTemplate.Core/Services/Data/`, so unit tests can run it against a real
database file without a UI head.

| Type | What it is |
|---|---|
| `IDataService` / `SqliteDataService` | Data access, migrations, transactions. |
| `SchemaMigrations` | The schema history, keyed on `PRAGMA user_version`. |
| `IsoDate` | The one place dates become text. |
| `IBackupService` / `BackupService` | JSON export and all-or-nothing restore. |
| `ExampleEntry` | **Placeholder.** One sample table so the rest has something to work on. |

Replace `ExampleEntry`, its `ExampleEntries` table and the `*EntriesAsync` methods with your own
model.

To show entries in a list, keep the collection in a view model, not in the page. On Windows, a public
`ObservableCollection` of records in a page doesn't compile. See [gotchas.md](./gotchas.md).

## Wiring

Both services are singletons registered in `App.RegisterServices`. The database is `AppTemplate.db` in
`ApplicationData.Current.LocalFolder`:

```csharp
services.AddSingleton<IDataService>(_ => new SqliteDataService(
    Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "AppTemplate.db")));
services.AddSingleton<IBackupService, BackupService>();
```

Keep the file name once you've released the app. With another name it starts with an empty database.

Nothing opens the database at startup. The first call into `IDataService` runs `InitializeAsync()`,
which applies pending migrations. Call it yourself during launch if you want a migration failure to
show up before the first page.
<!--#if (tests)-->

Tests pass a temp path instead. See `TempDatabase` in `tests/AppTemplate.Core.Tests/Services/Data/`.
<!--#endif-->

## Platforms
<!--#if (hasTvos)-->

**tvOS has no SQLite.** The packages and `Services/Data` are left out of that build, and the services
aren't registered. Code that uses them must be inside `#if !__TVOS__`. See [tvos.md](./tvos.md).
<!--#endif-->
<!--#if (hasWasm)-->

**WebAssembly** needs the `wasm-tools` workload to link SQLite. The database lives in the browser's
memory, and Uno copies `LocalFolder` to IndexedDB:

- Saved files load shortly after startup. `InitializeAsync` waits for that before it opens the
  database.
- Uno saves changes every 10 seconds. It also tries when the page closes or reloads, but the browser
  doesn't wait for that, so the last 10 seconds of changes can be lost.
- **An app open in two tabs can lose data.** Each tab loads the files once, at startup, and every save
  writes its whole copy back. So an idle tab replaces what another tab saved, within about 10 seconds.
  Uno tracks this in [uno#27877](https://github.com/unoplatform/uno/issues/27877).
- Nothing is saved if IndexedDB is unavailable, as in some private browsing modes.
- The data belongs to one browser and one site address. Clearing site data deletes it, so offer a
  backup if it matters.
- Apps in different folders of one domain share `LocalFolder`. The app's own file name keeps it from
  opening another app's database, but apps open at the same time can still overwrite each other's
  files. A domain or subdomain for each app avoids that.
<!--#endif-->

## Changing the schema

Append a step to `SchemaMigrations.All`, with the next version number:

```csharp
new(2, c => c.Execute("ALTER TABLE ExampleEntries ADD COLUMN Notes TEXT")),
```

- **Never edit a migration that has shipped.** Existing databases already ran it.
- **Write the schema in SQL**, not `CreateTable<T>()`. `CreateTable` adds missing columns on its own,
  so the shape would depend on the code that opened the database, not on its version.
- Each step **and its version bump commit in one transaction**. If the process dies part way, the next
  launch sees the old version and the old schema, and tries again.
- A database newer than the app (the user downgraded) makes `InitializeAsync` throw.

## Writing data

`SaveEntryAsync` uses plain SQL. sqlite-net's `InsertAsync` and `UpdateAsync` find properties by
reflection and raise trim warnings.

```csharp
await dataService.RunInTransactionAsync(async () =>
{
    await dataService.DeleteAllEntriesAsync();
    await dataService.SaveEntryAsync(entry);
});
```

Everything the body writes through the service commits together or not at all. A nested
`RunInTransactionAsync` joins the outer one.

sqlite-net locks per statement, not per transaction. So `SqliteDataService` makes writes from outside
a transaction wait until it ends. Send every new write method through the private `WriteAsync` helper.

Reads don't wait. A read from elsewhere can see rows that aren't committed yet.

## Dates

Always go through `IsoDate`: `yyyy-MM-dd` for dates and the `"O"` format for timestamps, both in the
invariant culture. A date written with the current culture can't be read back after the user switches
to a language with a different calendar.

## Backup and restore

`IBackupService.ExportAsync()` returns every entry plus the theme as indented JSON.
`ImportAsync(json)` replaces the current data with it:

1. A file without a `version` is read as `BackupFormat.LegacyVersion`. Versions newer than
   `BackupFormat.CurrentVersion` are refused.
2. **Everything is validated before anything is written.** One bad row rejects the whole file.
3. Settings are applied before data.
4. Data is replaced in one transaction. If writing fails, the data rolls back and the previous
   settings are restored.

The result carries a `BackupImportError` code, so the UI can show a localized message.

When the format changes, bump `BackupFormat.CurrentVersion` and convert older files in
`BackupService.ImportAsync` after the version check.

Serialization uses the source-generated `BackupJsonContext`. See
[json-aot-serialization.md](./json-aot-serialization.md).
