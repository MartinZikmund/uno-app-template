using Windows.Storage.Pickers;

namespace AppTemplate.Core.Services;

/// <summary>A platform's own file dialogs. Use <see cref="IFilePickerService"/>, which evens out their differences.</summary>
public interface IFilePickerPlatform
{
    bool CanOpen { get; }

    bool CanSave { get; }

    /// <param name="extensions">At least one, or <c>*</c> for every file.</param>
    /// <returns>An empty list when the user cancelled.</returns>
    Task<IReadOnlyList<PickedFile>> OpenAsync(string[] extensions, PickerLocationId startLocation, bool allowMultiple);

    /// <param name="name">Without the extension.</param>
    /// <returns>False when the user cancelled.</returns>
    Task<bool> SaveAsync(string name, string extension, string typeName, Stream content);
}
