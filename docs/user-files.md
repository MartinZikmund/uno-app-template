# Opening and saving files

Some data belongs in the user's own files: a backup, an export, a photo to attach. `IFilePickerService` shows the system's
dialogs for that, and evens out the differences between the platforms.

```csharp
using System.Text.Json;
using AppTemplate.Core.Services;

namespace AppTemplate.Core.ViewModels;

public partial class BackupViewModel(IFilePickerService filePicker, INoteStore notes) : ViewModelBase
{
    public bool CanExport => filePicker.CanSave;

    [RelayCommand]
    private async Task ExportAsync()
    {
        using MemoryStream backup = new(JsonSerializer.SerializeToUtf8Bytes(notes.Items, NotesJsonContext.Default.ListNote));
        if (await filePicker.SaveFileAsync("Notes", ".json", "Notes backup", backup))
        {
            // Saved. False means the user cancelled, so there's nothing to report.
        }
    }

    [RelayCommand]
    private async Task ImportAsync()
    {
        if (await filePicker.PickFileAsync([".json"]) is { } file)
        {
            await using var stream = await file.OpenReadAsync();
            notes.Replace(await JsonSerializer.DeserializeAsync(stream, NotesJsonContext.Default.ListNote));
        }
    }
}
```

`BackupViewModel`, `INoteStore` and `NotesJsonContext` are examples, not types in this repo. `PickFilesAsync` picks several
files at once, and an empty list instead of `[".json"]` offers every file.

Reading or writing can fail, for example when the disk is full. Catch that and tell the user.

## Things to know

- **Cancelling is normal.** You get `null`, an empty list or `false`, never an exception.
- **Hide what can't work.** `CanSave` is false on iPhone, iPad and Apple TV, and `CanOpen` on Apple TV. A call there does
  nothing and logs a warning.
- **Call it straight from a click.** Browsers only open a dialog right after one, and otherwise it looks as if the user had
  cancelled. Prepare the content first if that takes more than a moment.
- **One dialog at a time.** A second call while one is open counts as cancelled, so a double tap does no harm.
- **One save at a time.** While a file is still being written, `SaveFileAsync` returns `false` without a dialog and logs a
  warning. Opening files works meanwhile.
- **There's no path.** Android and browsers don't have one. Read the file from the stream.
- **Copy what you need to keep.** After a restart, the app may not be allowed to open the file again. Copy it into the
  app's own folder instead of remembering where it was.
- **The file may be in the cloud.** Then opening it waits for the download, which can take long or fail without a
  connection. Show progress, and don't open it just to look at its size.
- **Names aren't unique.** Two picked files can share one, and iOS makes up names for photos. Don't use them as keys.

## Photos

Pass `PickerLocationId.PicturesLibrary` as the start location, and Android and iOS show the user's photos instead of their
files. Neither needs a permission for it. If none of the extensions is a photo or a video, iOS shows the files instead.

```csharp
var photo = await filePicker.PickFileAsync([".jpg", ".png"], PickerLocationId.PicturesLibrary);
```

## File types a phone doesn't know

Android, iOS, Firefox and Safari don't filter by extension, but by the type behind it. For a less common extension such as
`.gpx`, that type has to be named, or the files can't be picked. Do it once at startup, in the constructor in `App.xaml.cs`:

```csharp
Uno.WinRTFeatureConfiguration.FileTypes.FileTypeToMimeMapping[".gpx"] = "application/gpx+xml";
Uno.WinRTFeatureConfiguration.FileTypes.FileTypeToUTTypeMapping[".gpx"] = "com.topografix.gpx";
```

Windows (WinUI) needs neither and has no such setting, so put the lines inside `#if HAS_UNO`.

The first is the MIME type, for Android and browsers. The second is Apple's
[uniform type](https://developer.apple.com/documentation/uniformtypeidentifiers), for iOS. If it isn't one of
[Apple's own](https://developer.apple.com/documentation/uniformtypeidentifiers/system-declared-uniform-type-identifiers), as
here, also declare it under `UTImportedTypeDeclarations` in the iOS `Info.plist`.

## What each platform does

| Platform | Open | Save |
| --- | --- | --- |
| Windows (WinUI) | The Windows App SDK's dialog | The same |
| Desktop on Windows and macOS | The system's dialog. The app's window waits until it closes. | The same |
| Desktop on Linux | The desktop's file dialog, through [XDG Desktop Portal](https://flatpak.github.io/xdg-desktop-portal/). Without the portal it looks cancelled, and the reason is only in the log. | The same |
| Android | The system's file picker, or a gallery app for photos | The system's file picker |
| iOS | Files, or the photo library | **Not supported** [yet](https://github.com/unoplatform/uno/issues/25667). |
| Chrome, Edge | The browser's dialog | The browser's dialog |
| Firefox, Safari | The browser's dialog | A download, usually without a dialog. `true` only means that it started. |
| Apple TV | **Not supported** | **Not supported** |

On the Mac App Store, the app also needs an entitlement, or the dialogs don't open.
<!--#if (useMacAppStore)-->
It's commented out in `Entitlements.plist`, see [mac-app-store.md](./mac-app-store.md#before-the-first-build).
<!--#endif-->

`FilePickerService` in `AppTemplate.Core` has the rules above. The platform part is `FilePickerPlatform`: one in `Services`,
and one in `Platforms/Windows` for WinUI. `FilePicker.js` in `Platforms/WebAssembly/WasmScripts` starts the
downloads and makes cancelling work in Firefox and Safari.
