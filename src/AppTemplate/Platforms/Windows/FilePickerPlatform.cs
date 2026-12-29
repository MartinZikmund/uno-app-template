using Microsoft.Windows.Storage.Pickers;
using PickerLocationId = Windows.Storage.Pickers.PickerLocationId;
using WindowsPickerLocationId = Microsoft.Windows.Storage.Pickers.PickerLocationId;

namespace AppTemplate.Services;

/// <summary>The Windows App SDK's dialogs. The older ones need a window handle, and fail when the app runs as administrator.</summary>
internal sealed class FilePickerPlatform(IWindowShellProvider windowShellProvider) : IFilePickerPlatform
{
    public bool CanOpen => true;

    public bool CanSave => true;

    public async Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple)
    {
        FileOpenPicker picker = new(windowShellProvider.Window.AppWindow.Id)
        {
            // Both enums have the same numbers.
            SuggestedStartLocation = (WindowsPickerLocationId)startLocation,
        };
        foreach (var extension in extensions)
        {
            picker.FileTypeFilter.Add(extension);
        }

        if (allowMultiple)
        {
            return (await picker.PickMultipleFilesAsync()).Select(ToPickedFile).ToList();
        }

        return await picker.PickSingleFileAsync() is { } file ? new[] { ToPickedFile(file) } : Array.Empty<PickedFile>();
    }

    public async Task<bool> SaveAsync(string name, string extension, string typeName, Stream content)
    {
        FileSavePicker picker = new(windowShellProvider.Window.AppWindow.Id)
        {
            SuggestedStartLocation = WindowsPickerLocationId.DocumentsLibrary,
            SuggestedFileName = name + extension,
        };
        picker.FileTypeChoices.Add(typeName, [extension]);

        if (await picker.PickSaveFileAsync() is not { } file)
        {
            return false;
        }

        await Task.Run(async () =>
        {
            await using var target = File.Create(file.Path);
            await content.CopyToAsync(target);
        });
        return true;
    }

    // Opening a file that's only in the cloud waits for its download, so not on the UI thread. The same goes for saving.
    private static PickedFile ToPickedFile(PickFileResult file) =>
        new(Path.GetFileName(file.Path), () => Task.Run<Stream>(() => File.OpenRead(file.Path)));
}
