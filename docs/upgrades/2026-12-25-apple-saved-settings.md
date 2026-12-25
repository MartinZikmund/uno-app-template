---
title: Keep people's saved settings on iOS and tvOS after the move to Uno 7
impact: breaking
features: []
platforms: [ios, tvos]
---

## Why

On iOS and tvOS, Uno 7 keeps `LocalSettings` in a new place, a separate store named `UnoApplicationData`. It
[doesn't move the old values by itself](https://platform.uno/docs/articles/migrating-to-uno-7/app-startup.html#application-settings-on-ios-and-tvos),
so everyone who updates from an Uno 6 build gets the default theme, language and every other setting back. The build
doesn't warn you, and [the Uno 7 note](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/upgrades/2026-11-09-uno-7.md)
didn't mention it until 2026-12-25.

The old values are still on people's devices, so an update can bring them back.

## Who is affected

Apps with the iOS or tvOS head that people have used in an Uno 6 build. Which steps you need depends on what you've
shipped since, TestFlight included:

- **No Uno 7 build yet:** only step 2.
- **An Uno 7 build without the call:** start with step 1.
- **Never an Uno 6 build:** nothing is lost, and you can skip this. The call does nothing in such an app.

## Steps

`mzuno-app upgrade --patch` delivers step 2, except where you've changed the same lines. Do step 1 before you ship it.

1. If you've shipped an Uno 7 build without the call, check your one-time flags first. The call works like this:

   - Old values come back, except for keys the Uno 7 build has written since. For those, the newer value wins.
   - All the old values are then deleted, including the ones that lost.

   That Uno 7 build found no settings, so it treated people as new users and wrote its flags to match: "already
   converted", "first start done", a data version. After the call, those flags sit next to old settings they don't describe.

   The template has one itself. `AppUpdater` takes a `LaunchCount` of 0 for a fresh install and sets `DataVersion` to the
   current one. If you've raised `ApplicationReleaseInfo.DataVersion` since your last Uno 6 release, those people's data
   skipped your migration, and it won't run after the call either.

   So go through every flag your app saves, and ask what it says about other settings, files or a database. If you need
   the old value to repair something, save it before the call deletes it. In `Main`, above step 2's code:

   ```csharp
   var settings = Windows.Storage.ApplicationData.Current.LocalSettings.Values;
   if (settings.ContainsKey("AppDataVersion") &&
       Foundation.NSUserDefaults.StandardUserDefaults.StringForKey("AppDataVersion") is { } oldVersion)
   {
       // In both places, so an Uno 7 build has already run here. Old values look like "System.Int32:1".
       settings["AppDataVersionBeforeUno7"] = oldVersion;
   }
   ```

   Your app can then repair the data when that key exists, and remove the key when it's done. Anything saved since the Uno
   7 build may already be in the new form, so don't convert everything blindly.

   Uno also saves `ApplicationLanguages.PrimaryLanguageOverride`, as `__Uno.PrimaryLanguageOverride`, and reads it before
   your own settings. If your app sets it at every start, that build stored your fallback language there, which wins over
   the old value: dates and numbers stay wrong for the whole first start after the fix. Before `MigrateSettings()`, remove
   that key from the new place if the old place has your app's own language choice and the new place doesn't.

2. In `src/AppTemplate/Platforms/iOS/Main.iOS.cs`, and in `src/AppTemplate/Platforms/tvOS/Main.tvOS.cs` if you have it:

   ```diff
   +using Uno.Storage;
    using Uno.UI.Hosting;
   ```

   ```diff
        public static void Main(string[] args)
        {
   +        // Uno 7 keeps settings in a new place. Move the ones Uno 6 saved before creating App, which already reads some.
   +        try
   +        {
   +            ApplicationDataMigrator.MigrateSettings();
   +        }
   +        catch (IOException)
   +        {
   +            // The old values are still in place, so the next launch tries again.
   +        }
   +
            var host = UnoPlatformHostBuilder.Create()
   ```

   If you already make the call in `App.OnLaunched`, move it here. Uno reads the saved language while it creates `App`,
   so from `OnLaunched` the first start after the update still uses the device's language.

The move is one-way: if someone goes back to an Uno 6 build afterwards, it won't find their settings.

## Verify

On a device or simulator, install your last Uno 6 build and change a few settings, the language too if your app offers it.
Install the new build over it, without uninstalling. The first start should already show your changes.

If you've shipped an Uno 7 build without the call, also go through it: Uno 6 build, then that build, then the new one.
Check that settings you didn't touch in the middle build come back, and that your flags still match the data.
