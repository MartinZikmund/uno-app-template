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

    public Task<bool> SaveAsync(string name, string extension, string typeName, Stream content) => throw new NotSupportedException();
#else
    public bool CanOpen => true;

    // Uno 7.0 can't save on iOS, but a later version will: https://github.com/unoplatform/uno/issues/25667
    public bool CanSave => !OperatingSystem.IsIOS();

    public async Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple)
    {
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

    public async Task<bool> SaveAsync(string name, string extension, string typeName, Stream content)
    {
#if __WASM__
        // Uno 7.0 would prepare a download too, but Safari throws or adds zeros to the file:
        // https://github.com/unoplatform/uno/issues/25683, https://github.com/unoplatform/uno/issues/25684
        if (OperatingSystem.IsBrowser() && !HasSaveDialog())
        {
            using MemoryStream copy = new();
            await content.CopyToAsync(copy);
            Download(name + extension, copy.ToArray());
            return true;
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
            return false;
        }

        await using var target = await file.OpenStreamForWriteAsync();

        // The file may exist and be longer.
        target.SetLength(0);
        await content.CopyToAsync(target);
        return true;
    }

    private static PickedFile ToPickedFile(StorageFile file) => new(file.Name, () => OpenReadAsync(file));

    private static async Task<Stream> OpenReadAsync(StorageFile file)
    {
        var stream = await file.OpenStreamForReadAsync();
#if __WASM__
        // The browser's stream throws on every read that isn't async, and most parsers have some.
        await using (stream)
        {
            MemoryStream copy = new();
            await stream.CopyToAsync(copy);
            copy.Position = 0;
            return copy;
        }
#else
        return stream;
#endif
    }
#if __WASM__

    // In Platforms/WebAssembly/WasmScripts/FilePicker.js.
    [JSImport("globalThis.FilePicker.hasSaveDialog")]
    private static partial bool HasSaveDialog();

    [JSImport("globalThis.FilePicker.download")]
    private static partial void Download(string name, byte[] content);
#endif
#endif
}
#endif
