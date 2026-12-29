---
title: Keep sign-in tokens where each system keeps passwords
impact: optional
features: []
platforms: []
---

## Why

The template only had `IPreferences`, which writes plain text into the app's settings. A sign-in token there can be read by
anyone who gets the file, and ends up in backups. Several apps wrote their own store for it.

`ISecretStore` reads, saves and removes a small secret by name. It uses the Keystore on Android, the Keychain on Apple's
systems, and the encryption for the signed-in user on Windows. On Linux and the web, which have no safe place the app can
count on, secrets stay in memory and `IsPersistent` is false. See
[secret-store.md](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/secret-store.md).

## Who is affected

Apps that sign the user in, or keep an API key the user enters. Skip this if yours has no secrets, or already stores them this
way.

If you skip it, set `"secretStore": "False"` in `.template-state.json`, so that later patches leave it out too.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 4 and 7, except where you've changed the same lines.

1. Copy these from the template, and replace `AppTemplate` with your app's name:

   - [`src/AppTemplate.Core/Services/Secrets/`](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate.Core/Services/Secrets).
     Leave out `KeychainSecretStore.cs` without a desktop head, and `ProtectedFileSecretStore.cs` without a Windows or desktop
     head
   - [`src/AppTemplate/Services/Secrets/`](https://github.com/MartinZikmund/uno-app-template/tree/main/src/AppTemplate/Services/Secrets)
   - with the tests feature,
     [`tests/AppTemplate.Core.Tests/Services/Secrets/`](https://github.com/MartinZikmund/uno-app-template/tree/main/tests/AppTemplate.Core.Tests/Services/Secrets),
     without the tests of the files you left out
   - [`docs/secret-store.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/secret-store.md), without its
     `<!--#if ...-->` and `<!--#endif-->` lines, and a line for it in `docs/README.md`

2. In `src/AppTemplate/App.xaml.cs`, register it in `RegisterServices`:

   ```csharp
   services.AddSingleton(SecretStores.Create);
   ```

   The file needs `using AppTemplate.Services.Secrets;`.

3. With a Windows or desktop head, add Microsoft's package for the encryption. In `src/Directory.Packages.props`:

   ```xml
   <PackageVersion Include="System.Security.Cryptography.ProtectedData" Version="11.0.1" />
   ```

   In `src/AppTemplate.Core/AppTemplate.Core.csproj`:

   ```xml
   <ItemGroup>
       <PackageReference Include="System.Security.Cryptography.ProtectedData" />
   </ItemGroup>
   ```

4. With an iOS head, add this to `src/AppTemplate/AppTemplate.csproj`. Without it, saving fails in the iPhone simulator:

   ```xml
   <ItemGroup Condition="'$(IsIOS)' == 'true' and $(RuntimeIdentifier.StartsWith('iossimulator'))">
       <CustomEntitlements Include="keychain-access-groups" Type="StringArray" Value="$(ApplicationId)" />
   </ItemGroup>
   ```

5. If your app keeps a token in `IPreferences` today, move it once, at startup. Replace the key and the name with yours:

   ```csharp
   if (preferences.TryGet<string>("RefreshToken", out var token) && !string.IsNullOrEmpty(token))
   {
       await secrets.SetAsync("refresh-token", token);
       preferences.Remove("RefreshToken");
   }
   ```

   Without a safe place (`IsPersistent` is false), this also takes the token out of the settings, so those users sign in again
   next time.

6. If your app has a store of its own, keep it, or read the old entry once and save it here before you delete the old code. The
   places differ, so signed-in users would be signed out otherwise.

7. In `.template-state.json`, add `"secretStore": "True"` to `options`, so that later upgrades include it.

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj --filter "FullyQualifiedName~Secrets"
```

Then sign in, close the app and start it again. On Android, iOS, Windows and macOS you're still signed in.
