using Windows.Storage.Pickers;

namespace AppTemplate.Core.Services;

/// <summary>
/// Lets the user open and save files with the system's dialogs. Call it on the UI thread, straight from a click.
/// See docs/user-files.md.
/// </summary>
public interface IFilePickerService
{
    /// <summary>False on Apple TV. Hide the button there.</summary>
    bool CanOpen { get; }

    /// <summary>False on Apple TV, iPhone and iPad. Hide the button there.</summary>
    bool CanSave { get; }

    /// <param name="extensions">With the dot, such as <c>.json</c>. An empty list offers every file.</param>
    /// <param name="startLocation">On phones, <see cref="PickerLocationId.PicturesLibrary"/> opens the photos instead of the files.</param>
    /// <returns>Null when the user cancelled.</returns>
    Task<PickedFile?> PickFileAsync(string[] extensions, PickerLocationId startLocation = PickerLocationId.DocumentsLibrary);

    /// <inheritdoc cref="PickFileAsync" path="/param" />
    /// <returns>An empty list when the user cancelled.</returns>
    Task<IReadOnlyList<PickedFile>> PickFilesAsync(string[] extensions, PickerLocationId startLocation = PickerLocationId.DocumentsLibrary);

    /// <param name="suggestedName">The user can change it. Characters that file names can't have are replaced.</param>
    /// <param name="extension">With the dot, such as <c>.json</c>.</param>
    /// <param name="typeName">What the dialog calls this type of file, such as "Backup".</param>
    /// <param name="content">Read from its current position. Have it ready before the click, see docs/user-files.md.</param>
    /// <returns>False when the user cancelled, or when another file is still being saved.</returns>
    Task<bool> SaveFileAsync(string suggestedName, string extension, string typeName, Stream content);
}
