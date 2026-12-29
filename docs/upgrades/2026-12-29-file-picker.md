---
title: A service for opening and saving files
impact: optional
features: []
platforms: []
---

## Why

Apps that open or save files each had to find out how the pickers work on every platform. `IFilePickerService` now does it,
and avoids these problems:

- On Windows, the older pickers need a window handle and fail when the app runs as administrator.
- In Firefox and Safari, `PickSingleFileAsync` never returns when the user cancels.
- In Safari, saving [throws](https://github.com/unoplatform/uno/issues/25683) or
  [adds zeros to the file](https://github.com/unoplatform/uno/issues/25684), depending on the version.
- In Chrome and Edge, a save that fails, for example on a full disk, looks as if it had worked.
- In browsers, any read that isn't `async` throws.
- Saving over a longer file leaves the end of the old one behind.
- On Android and iOS, a second picker while one is open can leave a call waiting forever.
- `FileSavePicker` throws on iOS and Apple TV. The service says so with `CanSave`, so you can hide the button.

## Who is affected

Apps that open or save the user's own files, or want to. To see whether yours has pickers of its own:

```bash
grep -rnE "FileOpenPicker|FileSavePicker|InitializeWithWindow" src
```

Skip this if yours doesn't need files. To keep a patch from adding the service, set `"filePicker": "False"` in
`.template-state.json`.

## Steps

`mzuno-app upgrade --patch` delivers steps 1 to 3 and 5, except where you've changed the same lines. Step 4 is always yours.

1. Copy these files from the template, and replace `AppTemplate` with your app's name:

   - [`src/AppTemplate.Core/Services/IFilePickerService.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/IFilePickerService.cs)
   - [`src/AppTemplate.Core/Services/FilePickerService.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/FilePickerService.cs)
   - [`src/AppTemplate.Core/Services/IFilePickerPlatform.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/IFilePickerPlatform.cs)
   - [`src/AppTemplate.Core/Services/PickedFile.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate.Core/Services/PickedFile.cs)
   - [`src/AppTemplate/Services/FilePickerPlatform.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Services/FilePickerPlatform.cs)
   - with a Windows head,
     [`src/AppTemplate/Platforms/Windows/FilePickerPlatform.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Platforms/Windows/FilePickerPlatform.cs).
     It needs Windows App SDK 1.8 or later
   - with a web head,
     [`src/AppTemplate/Platforms/WebAssembly/WasmScripts/FilePicker.js`](https://github.com/MartinZikmund/uno-app-template/blob/main/src/AppTemplate/Platforms/WebAssembly/WasmScripts/FilePicker.js)
   - with the tests feature,
     [`tests/AppTemplate.Core.Tests/Services/FilePickerServiceTests.cs`](https://github.com/MartinZikmund/uno-app-template/blob/main/tests/AppTemplate.Core.Tests/Services/FilePickerServiceTests.cs)
   - [`docs/user-files.md`](https://github.com/MartinZikmund/uno-app-template/blob/main/docs/user-files.md), and its line
     in `docs/README.md`

   If your app already has an `IFilePickerService` or a `FilePickerService`, rename yours first, or the two clash.

2. In `App.xaml.cs`, register them with the other services that belong to a window:

   ```csharp
   services.AddScoped<IFilePickerPlatform, FilePickerPlatform>();
   services.AddScoped<IFilePickerService, FilePickerService>();
   ```

3. With a web head, add the script to `AppTemplate.csproj`, and allow the code that calls it:

   ```xml
   <PropertyGroup Condition="'$(IsBrowserWasm)' == 'true'">
       <AllowUnsafeBlocks>true</AllowUnsafeBlocks>
   </PropertyGroup>
   <ItemGroup Condition="'$(IsBrowserWasm)' == 'true'">
       <EmbeddedResource Include="Platforms\WebAssembly\WasmScripts\FilePicker.js" />
   </ItemGroup>
   ```

4. Replace your own pickers. Before:

   ```csharp
   FileOpenPicker picker = new();
   InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(window));
   picker.FileTypeFilter.Add(".json");
   var file = await picker.PickSingleFileAsync();
   if (file is not null)
   {
       var text = await FileIO.ReadTextAsync(file);
   }
   ```

   After, with `IFilePickerService filePicker` from the constructor:

   ```csharp
   if (await filePicker.PickFileAsync([".json"]) is { } file)
   {
       using StreamReader reader = new(await file.OpenReadAsync());
       var text = await reader.ReadToEndAsync();
   }
   ```

   `SaveFileAsync` replaces `FileSavePicker` and writes the content too. Keep your own code where you need the file's path or
   a whole folder, because the service has neither.

5. In `.template-state.json`, add `"filePicker": "True"` to `options`, so that later upgrades include it.

For the Mac App Store, `src/AppTemplate/Platforms/Desktop/macOS/Entitlements.plist` also needs this. A patch leaves it to
you, because App Review asks about entitlements that an app doesn't use:

```xml
<key>com.apple.security.files.user-selected.read-write</key>
<true/>
```

## Verify

```bash
dotnet test tests/AppTemplate.Core.Tests/AppTemplate.Core.Tests.csproj
```

Then pick a file in the app, and cancel once before you do. With a web head, try that in Firefox or Safari too.
