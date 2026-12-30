# Storing secrets

Keep a sign-in token or another small secret in the place the system has for it. `IPreferences` isn't one: it writes plain
text into the app's settings. Ask for `ISecretStore` instead:

```csharp
using AppTemplate.Core.Services.Secrets;

namespace AppTemplate.Core.Services;

public sealed class SignInService(ISecretStore secrets)
{
    private const string RefreshToken = "refresh-token";

    public bool StaysSignedIn => secrets.IsPersistent;

    public Task<string?> RestoreAsync() => secrets.GetAsync(RefreshToken);

    public Task SignInAsync(string refreshToken) => secrets.SetAsync(RefreshToken, refreshToken);

    public Task SignOutAsync() => secrets.RemoveAsync(RefreshToken);
}
```

`SignInService` is an example, not a type in this repo. The store is a singleton, so any service or view model can use it.

- **A secret that isn't there is normal.** `GetAsync` returns null, and `RemoveAsync` does nothing. Treat null as signed out.
- **`IsPersistent` is false where the system has no safe place.** Secrets then stay in memory, and the user signs in again
  next time. Use it to say so, or to hide a "Stay signed in" switch. Nothing falls back to plain text.
- **When the system's store fails, you get a `SecretStoreException`.** It never contains the secret, but it does contain the
  name, so don't put an email address into one. Don't use two names that only differ in case either: some platforms take them
  for the same.
- **It's for small things.** To protect a large file, encrypt it and keep the key here.

## What each platform does

| Platform | Where secrets are | Who can read them | `IsPersistent` |
| --- | --- | --- | --- |
| Android | A file in the app's folder, encrypted with a key from the Android Keystore | This app | Yes |
| iOS, tvOS | The Keychain | This app | Yes |
| Windows, Desktop on Windows | Files in the app's folder that Windows encrypts for the user (DPAPI) | Every program the same user runs. No other user, and nobody who copies the files to another PC | Yes |
| Desktop on macOS | The user's login keychain | This app. For another one, macOS asks the user first | Yes |
| Desktop on Linux | Memory. The Secret Service that would fit isn't on every desktop | This app, until it closes | No |
| WebAssembly | Memory. Everything a browser stores can be read by any script on the page | This app, until the page closes or reloads | No |

Android, iOS and tvOS use Uno's
[`PasswordVault`](https://platform.uno/docs/articles/features/PasswordVault.html), which doesn't exist on the others.

Windows has a password vault too, but the app deliberately doesn't use it. It
[copies entries to the user's other PCs](https://learn.microsoft.com/windows/apps/develop/security/credential-locker), is
meant for passwords and not for larger tokens, and in an app like this one, which doesn't run in an AppContainer, it's open to
the user's other programs as well.

`SecretStores` in the app picks the store. The stores for Windows, macOS and memory are in
`src/AppTemplate.Core/Services/Secrets/`, and `VaultSecretStore` is in `src/AppTemplate/Services/Secrets/`. To write one for
Linux, derive from `SecretStoreBase` and return it there.

## Things to know

- **Dev and Prod builds don't share secrets.** Each has its own application id, and every place above goes by that.
- **An Android backup has the file but not the key.** After a restore on a new phone, or after a reinstall, the old secrets
  can't be decrypted. They count as missing, so the user signs in again. The same goes for files from another Windows PC, and
  when an administrator resets the user's Windows password.
- **On iPhone, iPad and Apple TV, the Keychain outlives the app.** Someone who deletes the app and installs it again is still
  signed in. If you don't want that, add this to `AppUpdater` and call it first in `EnsureAppUpToDateAsync`. `_secrets` is an
  `ISecretStore` and `_settings` an `IPreferences`, both from the constructor:

  ```csharp
  private async Task RemoveOldSecretsAsync()
  {
      const string pending = "RemoveOldSecrets";
      if (_preferences.LaunchCount == 0)
      {
          _settings.Set(pending, true);
      }

      if (!_settings.Get(pending, false))
      {
          return;
      }

      try
      {
          await _secrets.RemoveAsync("refresh-token");
          _settings.Remove(pending);
      }
      catch (SecretStoreException ex)
      {
          // The app has to start anyway. The next start tries again.
          _logger.LogWarning(ex, "Could not remove the secrets of an earlier install");
      }
  }
  ```

  While `RemoveOldSecrets` is set, the old token is still there, so don't sign the user in with it. Remove the setting when you
  save a new token, or the next start removes that one.

  Secrets also come along when the user moves to a new iPhone with an encrypted backup. A Mac keeps the entries too when the
  app is deleted, along with the app's settings.
- **Sign out while the app is in use, and have the server revoke the token too.** Removing a secret can fail, and it doesn't
  reach copies in a backup. Only the server can make sure that nobody uses the token again.
- **A locked iPhone keeps the Keychain closed.** Reading, saving and removing all throw a `SecretStoreException` then, which can
  happen to a task in the background. The user is still signed in, so try again when the app is in use.
- **On Android, a store that can't be read looks empty.** Uno only writes a warning to the log
  ([unoplatform/uno#28186](https://github.com/unoplatform/uno/issues/28186)). `RemoveAsync` then leaves the secret where it is
  without an error, and a new secret can replace all the others. This should be rare, because locking the phone doesn't cause it.
<!--#if (hasIos)-->
- **The iPhone simulator needs an entitlement.** An app with an `Entitlements.plist`, even an empty one, only gets into the
  simulator's Keychain if it names a Keychain group. Without one, every call throws, so `AppTemplate.csproj` adds a group for
  simulator builds. A device doesn't need it, because the provisioning profile takes care of that.
<!--#endif-->
- **macOS recognizes the app by its signature.** An unsigned or ad-hoc signed build is a new app every time you compile it, so
  macOS asks for the login password before it hands over what an earlier build saved. A build signed with your certificate
  isn't asked again after an update. For the number in a keychain error, run `security error <number>` in a terminal.
- **Two instances at once** read and write the same secrets. Nothing is cached, so each sees what the other saved last.
<!--#if (tests)-->

`SecretStoreContract` in `tests/AppTemplate.Core.Tests/Services/Secrets/` says what a store has to do. The tests for Windows and
macOS only run there, with a temporary folder and entries of their own in the real keychain.
<!--#if (ci && (hasWindows || hasDesktop))-->
The `test-platforms` job in `ci.yml` runs them on the systems your app has a store for. In a private repository that happens only
when you start the workflow by hand.
<!--#endif-->
<!--#endif-->
