---
title: Add SQLite storage with migrations and backup
impact: optional
features: [sqlite]
platforms: []
---

## Why

The template referenced SQLite but never used it. It now has a data service with versioned schema
migrations, transactions, and JSON backup and restore.

## Who is affected

Apps created with SQLite that want this code. Skip this if your app already has its own data layer, or
doesn't store structured data.

If your app already has this storage, there's nothing to do. This note first called the database `app.db`.
Keep that name if your app uses it: with a new name, the app starts with an empty database and no longer
reads the old one.

## Steps

1. If your app already has a database file at `ApplicationData.Current.LocalFolder` named `AppTemplate.db`,
   pick another name in step 5. The service decides which migrations to run from `PRAGMA user_version`.

2. Copy the whole
   [`Services/Data` folder](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate.Core/Services/Data)
   to `src/AppTemplate.Core/Services/Data`, and rename the `AppTemplate` namespaces. `BackupService` uses
   `IAppPreferences.Theme`.

3. Check that `src/AppTemplate.Core/AppTemplate.Core.csproj` and `src/AppTemplate/AppTemplate.csproj`
   reference the packages:

   ```xml
   <ItemGroup Condition="'$(IsTvOS)' != 'true'">
       <PackageReference Include="sqlite-net-e" />
       <PackageReference Include="SourceGear.sqlite3" />
   </ItemGroup>
   ```

   `src/Directory.Packages.props` needs their versions. The template uses these or later:

   ```xml
   <PackageVersion Include="sqlite-net-e" Version="1.11.285" />
   <PackageVersion Include="SourceGear.sqlite3" Version="3.53.4" />
   ```

4. If your app targets `net11.0-tvos`, keep the new code out of that build. Add this to
   `AppTemplate.Core.csproj`:

   ```xml
   <ItemGroup Condition="'$(IsTvOS)' == 'true'">
       <Compile Remove="Services/Data/**" />
   </ItemGroup>
   ```

5. In `src/AppTemplate/App.xaml.cs`, add the using:

   ```csharp
   #if !__TVOS__
   using AppTemplate.Core.Services.Data;
   #endif
   ```

   and register the services in `RegisterServices`:

   ```csharp
   #if !__TVOS__
   services.AddSingleton<IDataService>(_ => new SqliteDataService(
       Path.Combine(Windows.Storage.ApplicationData.Current.LocalFolder.Path, "AppTemplate.db")));
   services.AddSingleton<IBackupService, BackupService>();
   #endif
   ```

   Without tvOS, leave out the `#if` lines. Name the file after your app. Web apps in different folders of
   one domain share their files, so with a common name one app would open another app's database.

6. If you have `tests/AppTemplate.Core.Tests`, copy its
   [`Services/Data` folder](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests/Services/Data).
   Make `FakeAppPreferences` match your `IAppPreferences`. Remove its `OfferUserRating` property if your
   app has no rating prompt, and the `//#if` comments either way.

7. Optionally copy
   [`docs/sqlite-storage.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/sqlite-storage.md)
   and remove its `<!--#if ...-->` lines.

8. Replace `ExampleEntry` and migration 1 with your own model before you ship. After that, never edit a
   migration that has shipped.

A WebAssembly build with SQLite needs the `wasm-tools` workload.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
dotnet build src/AppTemplate/AppTemplate.csproj -f net11.0-desktop
```
