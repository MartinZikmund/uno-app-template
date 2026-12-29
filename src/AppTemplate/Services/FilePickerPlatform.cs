// Windows has newer dialogs, which Uno lacks. That head's version is in Platforms/Windows.
#if HAS_UNO
#if __WASM__
using System.Runtime.InteropServices.JavaScript;
#endif
#if !__TVOS__
using Windows.Storage;
#endif
using Windows.Storage.Pickers;

namespace AppTemplate.Services;

internal sealed partial class FilePickerPlatform : IFilePickerPlatform
{
#if __TVOS__
    // Apple TV has no files to pick or save.
    public bool CanOpen => false;

    public bool CanSave => false;

    public Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple) =>
        throw new NotSupportedException();

    public Task<Func<Stream, Task>?> PickSaveFileAsync(string name, string extension, string typeName) => throw new NotSupportedException();
#else
    // What Uno 7.0 takes for photos and videos on iOS.
    private static readonly string[] _mediaExtensions =
    [
        "*", ".jpg", ".jpeg", ".png", ".gif", ".tiff", ".tif", ".bmp", ".heic", ".heif", ".webp", ".ico", ".raw", ".svg", ".pdf",
        ".mov", ".mp4", ".m4v", ".avi", ".mkv", ".3gp", ".3g2", ".wmv", ".flv", ".f4v", ".mpg", ".mpeg", ".ts", ".webm",
    ];

    public bool CanOpen => true;

    // Uno 7.0 can't save on iOS, but a later version will: https://github.com/unoplatform/uno/issues/25667
    public bool CanSave => !OperatingSystem.IsIOS();

    public async Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple)
    {
        // For any other type, the photo library can't open on iOS, and Uno 7.0 never returns:
        // https://github.com/unoplatform/uno/pull/25890
        if (OperatingSystem.IsIOS()
            && startLocation is PickerLocationId.PicturesLibrary or PickerLocationId.VideosLibrary
            && !extensions.Any(extension => _mediaExtensions.Contains(extension, StringComparer.OrdinalIgnoreCase)))
        {
            startLocation = PickerLocationId.DocumentsLibrary;
        }

        FileOpenPicker picker = new() { SuggestedStartLocation = startLocation };
        foreach (var extension in extensions)
        {
            picker.FileTypeFilter.Add(extension);
        }

        if (allowMultiple)
        {
            return [.. (await picker.PickMultipleFilesAsync()).Select(ToPickedFile)];
        }

        return await picker.PickSingleFileAsync() is { } file ? [ToPickedFile(file)] : [];
    }

    public async Task<Func<Stream, Task>?> PickSaveFileAsync(string name, string extension, string typeName)
    {
#if __WASM__
        // Uno 7.0 would prepare a download too, but Safari throws or adds zeros to the file:
        // https://github.com/unoplatform/uno/issues/25683, https://github.com/unoplatform/uno/issues/25684
        if (OperatingSystem.IsBrowser() && !HasSaveDialog())
        {
            return content => DownloadAsync(name + extension, content);
        }

#endif
        FileSavePicker picker = new()
        {
            SuggestedStartLocation = PickerLocationId.DocumentsLibrary,
#if __WASM__
            // Uno 7.0 adds the extension even if it's there: https://github.com/unoplatform/uno/issues/25671
            SuggestedFileName = name,
#else
            // Linux doesn't add it.
            SuggestedFileName = name + extension,
#endif
        };
        picker.FileTypeChoices.Add(typeName, [extension]);

        if (await picker.PickSaveFileAsync() is not { } file)
        {
            return null;
        }

#if __WASM__
        return content => WriteAsync(file, content);
#else
        return content => Task.Run(() => WriteAsync(file, content));
#endif
    }

    private static async Task WriteAsync(StorageFile file, Stream content)
    {
        await using var target = await file.OpenStreamForWriteAsync();

        // The file may exist and be longer.
        target.SetLength(0);
        await content.CopyToAsync(target);

        // In Chrome and Edge, this is what writes the file. Without it, Uno 7.0 does so after closing, and only logs an error.
        await target.FlushAsync();
    }

    private static PickedFile ToPickedFile(StorageFile file) => new(file.Name, () => OpenReadAsync(file));

    private static async Task<Stream> OpenReadAsync(StorageFile file)
    {
#if __WASM__
        // The browser's stream throws on every read that isn't async, and most parsers have some.
        await using var stream = await file.OpenStreamForReadAsync();
        MemoryStream copy = new();
        await stream.CopyToAsync(copy);
        copy.Position = 0;
        return copy;
#else
        // Opening a file that's only in the cloud waits for its download, so not on the UI thread. The same goes for saving.
        return await Task.Run(() => file.OpenStreamForReadAsync());
#endif
    }
#if __WASM__

    private static async Task DownloadAsync(string name, Stream content)
    {
        using MemoryStream copy = new();
        await content.CopyToAsync(copy);
        if (OperatingSystem.IsBrowser())
        {
            Download(name, copy.ToArray());
        }

        // Starting it takes no time, so the second half of a double tap would download the file again.
        await Task.Delay(500);
    }

    // In Platforms/WebAssembly/WasmScripts/FilePicker.js.
    [JSImport("globalThis.FilePicker.hasSaveDialog")]
    private static partial bool HasSaveDialog();

    [JSImport("globalThis.FilePicker.download")]
    private static partial void Download(string name, byte[] content);
#endif
#endif
}
#endif
